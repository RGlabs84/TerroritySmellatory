using System;
using System.Collections.Generic;

namespace TerroritySmellatory
{
    /// <summary>How many founded outposts a side may hold (0.7.2): a guild's limit and a lone player's are two settings. They were one, MaxFoundedPerSide, until 0.7.1.</summary>
    public static class FoundLimits
    {
        public const int OldDefault = 1;

        public static int Of(CaptureSide side, int guild, int player) => side.IsGuild ? guild : player;

        /// <summary>The old single limit out of a settings file, when the server had set it to something of its own and the file has neither new one yet; else null.</summary>
        public static int? Carried(string[] lines)
        {
            int? old = null;
            foreach (string line in lines ?? new string[0])
            {
                int eq = line.IndexOf('=');
                if (eq < 0 || line.TrimStart().StartsWith("#", StringComparison.Ordinal)) continue;
                string key = line.Substring(0, eq).Trim();
                if (key == "MaxFoundedPerGuild" || key == "MaxFoundedPerPlayer") return null;
                if (key == "MaxFoundedPerSide" && int.TryParse(line.Substring(eq + 1).Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n) && n >= 0 && n != OldDefault) old = n;
            }
            return old;
        }
    }

    /// <summary>What an outpost nobody founded is called until an admin renames it (0.7.2).</summary>
    public static class OutpostNames
    {
        /// <summary>"Outpost 1", "Outpost 2"...: the lowest number no territory in the list uses already (the case of the letters does not matter).</summary>
        public static string Next(IReadOnlyList<Territory> all)
        {
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (all != null)
                foreach (Territory t in all)
                    if (t != null && !string.IsNullOrEmpty(t.Name)) taken.Add(t.Name.Trim());
            int n = 1;
            while (taken.Contains("Outpost " + n.ToString(System.Globalization.CultureInfo.InvariantCulture))) n++;
            return "Outpost " + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>The server's capture settings as one value (TSConfig.CaptureSettingsNow), so the rule below takes numbers and no game config.</summary>
    public struct CaptureSettings
    {
        /// <summary>Seconds one side alone in the circle needs to fill the bar.</summary>
        public float CaptureSeconds;

        /// <summary>Metres from the capture point, measured flat, within which a player counts as present.</summary>
        public float CaptureRadius;

        /// <summary>Players of one side that must be present together for its bar to rise. 1 or more.</summary>
        public int MinAttackers;

        /// <summary>Players of the holding side that must be connected for it to count as awake. 0 means always awake.</summary>
        public int MinDefendersOnline;

        /// <summary>How long a capture locks the outpost. 0 = no lock.</summary>
        public float LockMinutes;

        /// <summary>How long after its last holder logs off a holding side still counts as awake.</summary>
        public float GraceMinutes;

        /// <summary>A holding side none of whose players has been seen for this long has abandoned its outpost. 0 = never.</summary>
        public float AbandonDays;
    }

    /// <summary>One side and how many of its players stand in an outpost's circle right now.</summary>
    public struct SidePresence
    {
        public CaptureSide Side;
        public int Count;
    }

    /// <summary>
    /// One outpost's progress as the server remembers it: seconds on the bar and whose it is. Server memory only and NEVER saved, so a restart
    /// is an empty bar. <see cref="Seconds"/> is 0 whenever <see cref="Owner"/> is none.
    /// </summary>
    public sealed class CaptureProgress
    {
        public float Seconds;
        public CaptureSide Owner;
    }

    /// <summary>What one step decided. When <see cref="Captured"/> is true the caller makes <see cref="Taker"/> the holder; the progress has already been emptied.</summary>
    public struct CaptureStepResult
    {
        public CapturePhase Phase;
        public bool Captured;
        public CaptureSide Taker;
    }

    /// <summary>
    /// The capture rule, as plain functions the server calls once a second per outpost and the off-game harness checks case by case. No clock,
    /// no players, no game: times arrive as UTC ticks and who stands where as a list of sides.
    /// </summary>
    public static class CaptureMath
    {
        // ─────────────────────────────────────────────────────────────
        // THE LOCK, THE WATCH, THE SHIELD
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Seconds of lock left, rounded UP so a lock with any time left never reads 0 (<see cref="Locked"/> and this agree). 0 when never
        /// captured (ticks 0), when the lock is 0 minutes or not a number, and once it has run out. A capture time in the FUTURE (a clock set
        /// back, a hand-edited file) counts as "just now": the lock is its full length, never longer.
        /// </summary>
        public static int LockSecondsLeft(long capturedUtcTicks, long nowUtcTicks, float lockMinutes)
        {
            if (capturedUtcTicks <= 0L || !(lockMinutes > 0f) || float.IsInfinity(lockMinutes)) return 0;

            long lockTicks = (long)Math.Min((double)lockMinutes * TimeSpan.TicksPerMinute, long.MaxValue / 2);
            long elapsed = nowUtcTicks - capturedUtcTicks;
            if (elapsed < 0L) elapsed = 0L;
            long left = lockTicks - elapsed;
            if (left <= 0L) return 0;

            long seconds = (left + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond;
            return seconds > int.MaxValue ? int.MaxValue : (int)seconds;
        }

        /// <summary>Is the outpost still inside the lock a capture starts? (CaptureLockMinutes: saved with the capture, so a restart does not clear it.)</summary>
        public static bool Locked(long capturedUtcTicks, long nowUtcTicks, float lockMinutes) =>
            LockSecondsLeft(capturedUtcTicks, nowUtcTicks, lockMinutes) > 0;

        /// <summary>
        /// Are the holders awake - able to defend - right now? <paramref name="minDefendersOnline"/> 0 or less: always. Otherwise at least that
        /// many players of the holding side are connected (<paramref name="onlineNow"/>), or NONE are but the last was seen no longer ago than
        /// <paramref name="graceMinutes"/> (inclusive: seen exactly the grace ago still counts), which is the cushion after the last holder logs off.
        /// </summary>
        /// <remarks>
        /// WHY THE GRACE ONLY APPLIES WITH NOBODY ONLINE. The saved "seen" time is stamped while ANY holder is connected, so with some online it
        /// is always fresh; letting that count would make MinDefendersOnline above 1 do nothing (one holder online would keep the outpost
        /// awake). A side with 1 holder online and 3 needed is therefore away, and shielded, until two more arrive.
        /// </remarks>
        public static bool HoldersAwake(int onlineNow, long holderSeenUtcTicks, long nowUtcTicks, int minDefendersOnline, float graceMinutes)
        {
            if (minDefendersOnline <= 0) return true;
            if (onlineNow >= minDefendersOnline) return true;
            if (onlineNow > 0) return false;
            if (holderSeenUtcTicks <= 0L || !(graceMinutes > 0f) || float.IsInfinity(graceMinutes)) return false;

            long graceTicks = (long)Math.Min((double)graceMinutes * TimeSpan.TicksPerMinute, long.MaxValue / 2);
            long ago = nowUtcTicks - holderSeenUtcTicks;
            return ago <= graceTicks;
        }

        /// <summary>
        /// Have the holders been gone so long the outpost is abandoned (so it can be taken with nobody to defend it)? False when no holder was
        /// ever seen (ticks 0: unknown, never guessed as long ago) and when AbandonDays is 0 (never abandoned). At exactly the limit: abandoned.
        /// </summary>
        public static bool Abandoned(long holderSeenUtcTicks, long nowUtcTicks, float abandonDays)
        {
            if (holderSeenUtcTicks <= 0L || !(abandonDays > 0f) || float.IsInfinity(abandonDays)) return false;
            long limit = (long)Math.Min((double)abandonDays * TimeSpan.TicksPerDay, long.MaxValue / 2);
            return nowUtcTicks - holderSeenUtcTicks >= limit;
        }

        /// <summary>
        /// Rule 4, the standard's shield: it takes no damage while the outpost is held AND (locked, or its holders are away and have not
        /// abandoned it). Locked wins when both apply, so the bar can show how long the lock has left.
        /// </summary>
        public static ShieldReason ShieldOf(bool held, bool locked, bool awake, bool abandoned)
        {
            if (!held) return ShieldReason.None;
            if (locked) return ShieldReason.Locked;
            if (!awake && !abandoned) return ShieldReason.HoldersAway;
            return ShieldReason.None;
        }

        /// <summary>Is the point (px, pz) within <paramref name="radius"/> of (cx, cz)? Flat: height is not an argument. The edge counts as inside; a NaN never does.</summary>
        public static bool InCircle(float px, float pz, float cx, float cz, float radius)
        {
            float dx = px - cx;
            float dz = pz - cz;
            float d2 = dx * dx + dz * dz;
            return radius >= 0f && d2 <= radius * radius;
        }

        /// <summary>The bar as a fraction, 0 to 1.</summary>
        public static float Fraction(CaptureProgress progress, in CaptureSettings s)
        {
            if (progress == null || !(progress.Seconds > 0f)) return 0f;
            float f = progress.Seconds / Math.Max(0.001f, s.CaptureSeconds);
            return f > 1f ? 1f : f;
        }

        // ─────────────────────────────────────────────────────────────
        // THE STEP
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// One tick of one outpost (rule 5, and rule 6 when <paramref name="standardRule"/> is false). MUTATES <paramref name="progress"/>.
        /// <paramref name="present"/> holds every side with at least one player in the circle (alive, within CaptureRadius, not an admin in god
        /// or ghost mode: the caller decides who is present, this decides what presence does).
        /// </summary>
        /// <remarks>
        /// WITH THE KIT (standardRule true). A held outpost has its standard standing and no progress exists: the bar is emptied and the phase is
        /// Shielded or Idle. Breaking the standard makes it neutral (holder None), and then:
        ///   * Every side in the circle is equal - the old holders too, they are simply one more side in <paramref name="present"/>.
        ///   * Two or more sides present: Contested, nothing moves, whoever owns the bar.
        ///   * One side present and the bar is empty or its own: it rises, if that side has at least MinAttackers present. Below MinAttackers it
        ///     neither rises nor falls.
        ///   * The bar's owner is not in the circle (nobody is, or only another side): it falls at twice the rate it rises. Another side
        ///     starts only from zero, so a side cannot walk in and finish somebody else's progress.
        ///   * Full: <see cref="CaptureStepResult.Captured"/>, the taker named, the bar emptied.
        ///
        /// WITHOUT THE KIT (standardRule false, so there is no standard to break). A held outpost is taken the old way, with the HOLDERS as the
        /// defenders: the holding side can never own the bar, it present with an attacker freezes it, and a bar can START only while the outpost
        /// is not shielded (locked, or its holders away). A bar already above zero runs to its end whatever the shield does: logging off does not
        /// save an outpost under attack.
        ///
        /// 0.7.4: CLOSED by another mod on the server (<see cref="ShieldReason.Closed"/>) counts on neutral ground too: no bar starts there, and a running one
        /// runs on, as above. <paramref name="rate"/> is how fast a bar RISES (1 as always; it falls as it always did); anything not a number above zero is 1.
        /// </remarks>
        public static CaptureStepResult Step(CaptureProgress progress, CaptureSide holder, bool standardRule, ShieldReason shield,
            IReadOnlyList<SidePresence> present, float dt, in CaptureSettings s, float rate = 1f)
        {
            var result = new CaptureStepResult { Phase = CapturePhase.Idle, Captured = false, Taker = CaptureSide.None };
            if (progress == null) return result;
            if (!(dt > 0f) || float.IsInfinity(dt)) dt = 0f;
            bool held = !holder.IsNone;

            // The standard stands: nothing to capture, nothing remembered.
            if (standardRule && held)
            {
                Empty(progress);
                result.Phase = shield != ShieldReason.None ? CapturePhase.Shielded : CapturePhase.Idle;
                return result;
            }

            // A bar with no seconds has no owner, and an owner with no bar is nobody: either way the next side to start is the one standing there.
            if (!(progress.Seconds > 0f) || progress.Owner.IsNone) Empty(progress);

            // The old way: a start is refused while shielded. A running attack (seconds above zero) is not stopped by the shield coming on.
            if (shield != ShieldReason.None && (held || shield == ShieldReason.Closed) && progress.Seconds <= 0f)
            {
                result.Phase = CapturePhase.Shielded;
                return result;
            }

            // The sides that are really here (a side listed twice counts once, with both counts).
            var sides = new List<SidePresence>(present?.Count ?? 0);
            if (present != null)
            {
                for (int i = 0; i < present.Count; i++)
                {
                    SidePresence p = present[i];
                    if (p.Count <= 0 || p.Side.IsNone) continue;
                    int at = sides.FindIndex(x => x.Side == p.Side);
                    if (at < 0) sides.Add(p);
                    else sides[at] = new SidePresence { Side = sides[at].Side, Count = sides[at].Count + p.Count };
                }
            }

            // Two sides or more: nothing moves.
            if (sides.Count >= 2)
            {
                result.Phase = CapturePhase.Contested;
                return result;
            }

            if (sides.Count == 1)
            {
                SidePresence only = sides[0];

                // The holders (the old way only) can defend but never take: with them alone in the circle an attacker's bar drains.
                bool defendersAlone = held && only.Side == holder;
                if (!defendersAlone)
                {
                    if (progress.Seconds <= 0f)
                    {
                        progress.Owner = only.Side;
                        progress.Seconds = 0f;
                    }

                    if (only.Side == progress.Owner)
                    {
                        int need = Math.Max(1, s.MinAttackers);
                        if (only.Count < need) return result;   // not enough of them: the bar holds where it is (Idle)

                        progress.Seconds += dt * (rate > 0f && !float.IsInfinity(rate) ? rate : 1f);
                        result.Phase = CapturePhase.Rising;
                        if (progress.Seconds >= Math.Max(0.001f, s.CaptureSeconds))
                        {
                            result.Captured = true;
                            result.Taker = only.Side;
                            Empty(progress);
                        }
                        return result;
                    }
                }
            }

            // Nobody here, or nobody who owns the bar: it drains at twice the rate it fills.
            if (progress.Seconds > 0f)
            {
                progress.Seconds -= 2f * dt;
                result.Phase = CapturePhase.Falling;
                if (progress.Seconds <= 0f) Empty(progress);
            }
            return result;
        }

        private static void Empty(CaptureProgress progress)
        {
            progress.Seconds = 0f;
            progress.Owner = CaptureSide.None;
        }
    }
}
