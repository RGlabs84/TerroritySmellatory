namespace TerroritySmellatory
{
    // 9L (0.7.0): the few lines the hammer tools and console commands put in the middle of the PLAYER'S screen (Integration/Commands.cs, Say). What the same
    // commands print in the F5 console stays English (see the note at the top of Commands.cs): this table is only for the centre-screen message.
    internal static partial class TSLocalization
    {
        private static readonly (string key, string english)[] CommandRows =
        {
            ("ts_cmd_no_territory", "No territory here"),
            ("ts_cmd_combine_pick", "Now place inside the territory to join into '$1'"),
            ("ts_cmd_combine_cancel", "Combine cancelled"),
            ("ts_cmd_combine_join", "Joining '$1' into '$2'"),

            // The remove tool asks for a second use: "Place again inside 'X' (#3) within 6 s to REMOVE it - all 2 parts (the sub-territory inside it stays)".
            // $4 is what the next three rows build (empty, or " - " and the parts, or " (" and what stays, or both); the console prints the English.
            ("ts_cmd_remove_ask", "Place again inside '$1' (#$2) within $3 s to REMOVE it$4"),
            ("ts_cmd_remove_all", "all $1 parts"),
            ("ts_cmd_remove_kept_one", "the sub-territory inside it stays"),
            ("ts_cmd_remove_kept_many", "the $1 sub-territories inside it stay"),
        };
    }
}
