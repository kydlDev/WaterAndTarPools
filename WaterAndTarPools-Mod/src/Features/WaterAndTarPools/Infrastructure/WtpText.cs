// WtpText.cs - The player-facing English text of WaterAndTarPools (pool tab, sign menu, sign piece). ...

using System.Collections.Generic;

namespace WaterAndTarPools;

/// <summary>
///     The player-facing English text of WaterAndTarPools (pool tab, sign menu, sign piece). Keys start with wtp_;
///     registered with KydlCore.Common.Loc in Plugin.Awake.
/// </summary>
internal static class WtpText
{
    internal static readonly Dictionary<string, string> En = new()
    {
        { "wtp_piece_sign", "Pool sign" },
        {
            "wtp_piece_sign_desc",
            "A sign post for a pool. Build it on a pool (or within 5 m of one): a pool the pump made or a tar pit. " +
            "Give the pool a name (E). Named pools are listed in the Named pools tab of the KY hub (F6)."
        },
        { "wtp_sign_edit", "Edit sign" },
        { "wtp_sign_need_pool", "A pool sign has to stand on a pool or within {0} m of one (pump pool or tar pit)" },
        { "wtp_sign_pool_none", "No pool within 5 m" },
        { "wtp_sign_pool_ok", "Names the pool here" },
        { "wtp_sign_pool_taken", "This pool has a sign already (one sign per pool)" },
        { "wtp_sign_unnamed", "Unnamed pool sign" },
        { "wtp_ui_align", "Alignment" },
        { "wtp_ui_all", "All" },
        { "wtp_ui_auto", "Auto" },
        { "wtp_ui_bold", "Bold" },
        { "wtp_ui_cancel", "Cancel" },
        { "wtp_ui_center", "Centre" },
        { "wtp_ui_clear", "Clear" },
        { "wtp_ui_colour", "Colour" },
        { "wtp_ui_emoji", "Emoji" },
        { "wtp_ui_emoji_note", "Emoji always use the game's emoji font, whatever font the name has." },
        { "wtp_ui_esc_close", "Esc to close" },
        { "wtp_ui_font", "Font" },
        { "wtp_ui_font_default", "Default" },
        { "wtp_ui_gradient", "Gradient" },
        { "wtp_ui_italic", "Italic" },
        { "wtp_ui_left", "Left" },
        { "wtp_ui_letters", "Letter colours" },
        {
            "wtp_ui_letters_note",
            "Click letters to select them, then pick a colour below: the selected letters take it at once. Gradient " +
            "runs from the text colour to the picked colour."
        },
        { "wtp_ui_letters_reset", "Every letter had its own colour - cleared, so the text colour shows" },
        { "wtp_ui_my_style", "My style" },
        { "wtp_ui_name", "Name" },
        { "wtp_ui_name_full", "The name is full." },
        { "wtp_ui_none", "None" },
        { "wtp_ui_paint", "Paint" },
        { "wtp_ui_pool_noportal", "No portal in this world" },
        { "wtp_ui_pool_portal", "Closest portal: {0} ({1} m)" },
        { "wtp_ui_pool_portal_unnamed", "(no name)" },
        { "wtp_ui_pool_pos", "Position {0}, {1} (height {2})" },
        { "wtp_ui_pools", "Named pools" },
        { "wtp_ui_pools_close", "{0} or Esc to close" },
        { "wtp_ui_pools_count", "{0} pool(s)" },
        { "wtp_ui_pools_loading", "Asking the server..." },
        { "wtp_ui_pools_none", "No pool has a named sign yet. Build a pool sign at a pool and name it (E)." },
        {
            "wtp_ui_pools_note",
            "Pools with a named pool sign, anywhere in the world. Your style choice is only on your screen."
        },
        { "wtp_ui_pools_title", "Named pools" },
        { "wtp_ui_pref", "Preferred style" },
        { "wtp_ui_pref_failed", "Saving the preferred style failed (see the log)." },
        { "wtp_ui_pref_none", "No preferred style saved yet." },
        { "wtp_ui_pref_save", "Save preferred style" },
        { "wtp_ui_pref_saved", "Preferred style saved." },
        { "wtp_ui_pref_use", "Use preferred style" },
        { "wtp_ui_pref_used", "Preferred style loaded - Save to keep it." },
        { "wtp_ui_rainbow", "Rainbow" },
        { "wtp_ui_refresh", "Refresh" },
        { "wtp_ui_reset", "Reset to default style" },
        { "wtp_ui_reset_done", "Default style loaded - Save to keep it." },
        { "wtp_ui_right", "Right" },
        { "wtp_ui_save", "Save" },
        { "wtp_ui_select_first", "Select some letters first." },
        { "wtp_ui_sign_title", "Pool sign" },
        { "wtp_ui_size", "Size" },
        { "wtp_ui_spacing", "Letter spacing" },
        { "wtp_ui_strike", "Strike" },
        { "wtp_ui_style", "Style" },
        { "wtp_ui_style_ashlands", "Ashlands" },
        { "wtp_ui_style_default", "Default ({0})" },
        { "wtp_ui_style_game", "Game water" },
        { "wtp_ui_style_lake", "Lake" },
        { "wtp_ui_style_notset", "Not set" },
        { "wtp_ui_style_tropical", "Tropical" },
        { "wtp_ui_tar_pool", "Tar pool (no water styles)" },
        { "wtp_ui_text", "Text" },
        { "wtp_ui_underline", "Underline" },
        { "wtp_ui_upper", "Upper case" },
        { "wtp_ui_world_style", "World water style" },
        { "wtp_ui_world_style_admin_only", "Only a server admin can change this." },
        { "wtp_ui_world_style_all", "All pools" },
        {
            "wtp_ui_world_style_note",
            "Every pool in this world shows this style for every player. A player's own choice for a pool (below) " +
            "still wins on their screen. Not set: each player's config decides."
        },
        { "wtp_ui_col_position", "Position" },
        { "wtp_ui_col_portal", "Closest portal" }
    };
}
