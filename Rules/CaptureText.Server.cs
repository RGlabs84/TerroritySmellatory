namespace TerroritySmellatory
{
    // The words the SERVER side of the capture rule needs for a player (the rule's own text: console and admin-request replies stay English
    // and do not belong here). One file per builder, so nobody edits another's table: this one is Rules/Capture.cs's. English only; the
    // localization builder's loader (Core/TSLocalization.cs) adds the other languages from the translation files by key.
    internal static partial class TSLocalization
    {
        private static readonly (string key, string english)[] ServerRows = new (string key, string english)[0];
    }
}
