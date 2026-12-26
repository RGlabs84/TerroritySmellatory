namespace TerroritySmellatory
{
    // The words the PLAYER'S OWN GAME uses to say what the server told it: the capture bar, the notices ("X took Y"), the refusal when a standard
    // is not allowed. What the server sends is never a sentence but a CaptureNotice kind with names in it, and each player's game words it here, in
    // that player's language. One file per builder, so nobody edits another's table: this one is Rules/CaptureClient.cs's, Rules/CaptureHud.cs's and
    // Rules/CaptureRules.cs's. English only; the localization builder's loader (Core/TSLocalization.cs) adds the other languages from the translation
    // files by key.
    //
    // RULES FOR A ROW (9L): a key is ts_capture_<name>; $1, $2 are the words the caller passes, in order, and no other $ may appear (a translation
    // keeps every $n and adds no other $); no [word] (the harness and the translation check read it as a missing token); no em dash.
    internal static partial class TSLocalization
    {
        private static readonly (string key, string english)[] ClientRows =
        {
            // ── notices (Rules/CaptureClient.cs). Names: $1 and $2 are a side's or an outpost's name, already cleaned.
            ("ts_capture_underattack", "$1 is under attack"),
            ("ts_capture_taken", "$1 took $2"),
            ("ts_capture_fallen", "The standard of $1 has fallen. The ground is anyone's."),
            ("ts_capture_fallen_held", "$2 lost the standard of $1. The ground is anyone's."),
            ("ts_capture_founded", "$1 raised $2"),
            ("ts_capture_expired", "$1 was never taken and is no more"),
            ("ts_capture_restored", "The standard of $1 fell while it was shielded. It has been put back."),
            ("ts_capture_marked", "$1 is marked and unclaimed. Its standard goes up for whoever takes it."),
            ("ts_capture_reset", "$1 belongs to nobody again."),
            ("ts_capture_someone", "Someone"),
            ("ts_capture_an_outpost", "an outpost"),

            // ── a standard that did not found an outpost: the reason (shown by the up-front check too), then what became of the materials
            ("ts_capture_found_disabled", "Players may not found outposts on this server."),
            ("ts_capture_found_toomany", "Your side already holds as many outposts as it may."),
            ("ts_capture_found_tooclose", "Too close to another outpost. Their standards must stand at least $1 m apart."),
            ("ts_capture_found_inside", "An outpost cannot be founded inside another territory."),
            ("ts_capture_found_unknown", "The server could not tell who you are, so it founded nothing."),
            ("ts_capture_found_territories", "This world has no room for another territory."),
            ("ts_capture_found_readonly", "The territory list is read-only on this server, so nothing was founded."),
            ("ts_capture_found_other", "The server refused to found an outpost here."),
            ("ts_capture_refund", "Your materials were returned."),
            ("ts_capture_refund_ground", "Your materials were returned. Some lie at your feet: your pack was full."),

            // ── building near a standard (Rules/CaptureRules.cs): vanilla's own refusal says only "private zone"
            ("ts_capture_no_build", "Nothing may be built or removed this close to the standard of $1."),

            // ── the capture bar (Rules/CaptureHud.cs)
            ("ts_capture_hud_rising", "$1 is taking the ground"),
            ("ts_capture_hud_falling", "$1 is losing hold"),
            ("ts_capture_hud_contested", "Contested"),
            ("ts_capture_hud_shield_away", "The holders of $1 are away. It cannot be taken now."),
            ("ts_capture_hud_shield_locked", "$1 was taken a short while ago. It cannot be attacked for $2."),
            ("ts_capture_hud_shield_closed", "$1 cannot be taken now: too few players of one side are on."),
        };
    }
}
