using System;
using System.Reflection;
using BepInEx.Bootstrap;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>
    /// 0.7.3: QuestyMcTreasureface (guid wubarrk.questymctreasureface, assembly QuestMod, 0.1.0 or newer), reached by reflection on the
    /// SERVER, to hand it this world's territories as quest areas (Integration/QuestAreas.cs holds the rules and the document).
    /// </summary>
    /// <remarks>
    /// SERVER AUTHORITATIVE. Only the game that runs the world (a dedicated server, or a host once its world is loaded) ever calls; a
    /// client's game never does, and the quest mod refuses a client's call anyway. Territories come from the server's own store, never
    /// from a client.
    ///
    /// SOFT DEPENDENCY. No assembly reference, no BepInDependency. The quest mod is looked for once, the first time a world is up (every
    /// plugin is loaded by then); absent, one line says so and nothing else ever happens.
    /// </remarks>
    internal static class QuestBridge
    {
        internal const string Guid = "wubarrk.questymctreasureface";
        internal const string AssemblyName = "QuestMod";

        private static bool _resolved;
        private static QuestAreas.Sync _sync;

        /// <summary>The sync, once the quest mod was looked for; null before. Read by the end-to-end rigs.</summary>
        internal static QuestAreas.Sync State => _sync;

        /// <summary>Run every frame from the plugin's update; does its work only on the server with the world's territories loaded.</summary>
        internal static void Tick()
        {
            bool serverUp = TerritoryServer.Active && TerritoryStore.IsLoaded;
            if (!_resolved)
            {
                if (!serverUp) return;
                Resolve();
            }
            _sync.Tick(serverUp, TerritoryStore.WorldUid, TerritoryServer.Revision, () => TerritoryStore.Effective, Time.realtimeSinceStartup);
        }

        private static void Resolve()
        {
            _resolved = true;
            Func<string, string, bool> call = null;
            try
            {
                Assembly asm = null;
                string version = "";
                if (Chainloader.PluginInfos.TryGetValue(Guid, out BepInEx.PluginInfo info) && info.Instance != null)
                {
                    asm = info.Instance.GetType().Assembly;
                    version = " " + info.Metadata.Version;
                }
                else
                {
                    foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                        if (a.GetName().Name == AssemblyName) { asm = a; break; }
                }

                if (asm == null)
                    Plugin.Log.LogInfo("Quest areas: QuestyMcTreasureface is not installed, so no territory is handed to it.");
                else
                {
                    call = QuestAreas.Link.Find(asm, out string why);
                    if (call == null)
                        Plugin.Log.LogWarning($"Quest areas: QuestyMcTreasureface{version} is installed but {why}: no territory is handed to it (0.1.0 or newer has RegisterAreas).");
                    else
                        Plugin.Log.LogInfo($"Quest areas: QuestyMcTreasureface{version} found: each territory narrows the quest set named after it to its ground.");
                }
            }
            catch (Exception ex)
            {
                call = null;
                Plugin.Log.LogWarning("Quest areas: looking for QuestyMcTreasureface failed, so no territory is handed to it: " + ex.Message);
            }
            _sync = new QuestAreas.Sync(call, s => Plugin.Log.LogInfo(s), s => Plugin.Log.LogWarning(s));
        }
    }
}
