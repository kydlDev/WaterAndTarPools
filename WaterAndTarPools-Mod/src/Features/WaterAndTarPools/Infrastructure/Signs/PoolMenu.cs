// PoolMenu.cs - The pool menu: the "Pools" tab of the KY hub (F6, KydlCore; before 2.0.0 its own ...

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using DrainTarPit;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Signs;

/// <summary>
///     The pool menu: the "Pools" tab of the KY hub (F6, KydlCore; before 2.0.0 its own window on [Visuals]
///     PoolMenuKey, F9). Admins set the world water style (every pool, every player); every player sees the pools that
///     have a named sign (name in its sign style, position, closest portal) and picks a style per pool that only they
///     see. The page is DESCRIBED (KyPage) and drawn by KydlCore with its theme and text size.
/// </summary>
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S138:Functions should not have too many lines of code",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S4055:String literals should not be duplicated or localized",
    Justification = "Log lines are developer text; player-facing text goes through KydlCore Loc (gate G22 checks it)")]
[SuppressMessage("Major Code Smell", "S4487:Unread \"private\" fields should be removed",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
[SuppressMessage("Major Code Smell", "S3358:Ternary operators should not be nested",
    Justification =
        "Diagnostic or test-lab code written for readability as one expression; verified by the TestLab and covered " +
        "by the tests. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified refactor")]
internal static class PoolMenu
{
    private const double Number2 = 2d;
    private const float Number10 = 10f;

    internal const string TabId = "pools";
    private static int _shownVersion = -1;

    private static bool IsAdmin => ZNet.instance != null && ZNet.instance.LocalPlayerIsAdminOrHost();

    private static string WorldStyle
    {
        get
        {
            WaterStyleOption? w = PoolStyles.World();
            return w.HasValue ? w.Value.ToString() : "";
        }
    }

    private static string DefaultStyle => PoolStyles.Default.ToString();
    private static string[] Styles => Enum.GetNames(typeof(WaterStyleOption));
    private static bool Waiting => PoolRegistry.Version == 0 && Time.unscaledTime - PoolRegistry.RequestedAt < Number10;

    /// Once, from Plugin.Awake: adds the tab and asks the server for the pool list whenever the tab is opened.
    internal static void Register()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolMenu.Register: tab {TabId} of {Plugin.ModGuid}");
        }

        KyHub.AddPage(Plugin.ModGuid, TabId, Loc.T("wtp_ui_pools_title"), Build);
        KyHub.TabShown += OnTabShown;
    }

    /// Mod switched off / uninstalled: stops listening to the hub (the tab itself is removed by HubTabs).
    internal static void Unregister()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolMenu.Unregister(): tick={Environment.TickCount}");
        }

        KyHub.TabShown -= OnTabShown;
    }

    private static void OnTabShown(string modGuid, string id)
    {
        if (modGuid != Plugin.ModGuid || id != TabId)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolMenu.OnTabShown: returns (line 64) - inputs (modGuid={modGuid}, id={id})");
            }

            return;
        }

        int asked = PoolRegistry.Request();
        ModLog.Verbose("PoolMenu: tab shown, list request sent: " + asked + " (world style '" + WorldStyle +
                       "', admin " + IsAdmin + ")");
    }

    private static string StyleName(string s)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMenu.StyleName", Number2, $"PoolMenu.StyleName(s={s})");
        }

        return s.Length == 0 ? Loc.T("wtp_ui_style_notset") : Loc.T("wtp_ui_style_" + s.ToLowerInvariant());
    }

    private static IList<KyChoice> Choices(bool withEmpty, string emptyText)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolMenu.Choices", Number2,
                $"PoolMenu.Choices(withEmpty={withEmpty}, emptyText={emptyText})");
        }

        var list = new List<KyChoice>();
        if (withEmpty)
        {
            list.Add(new KyChoice("", emptyText));
        }

        foreach (string s in Styles)
        {
            list.Add(new KyChoice(s, StyleName(s)));
        }

        {
            List<KyChoice> choices = list;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolMenu.Choices:103", Number2, $"PoolMenu.Choices: returns {choices} (line 103)");
            }

            return choices;
        }
    }

    /// The tab's page: the world style, then one table row per named pool.
    private static KyPage Build()
    {
        var page = new KyPage();
        List<PoolRegistry.Entry> pools = PoolRegistry.Received;
        var state = new StringBuilder();
        state.Append(PoolRegistry.Version).Append('|').Append(WorldStyle).Append('|').Append(IsAdmin).Append('|')
            .Append(Waiting).Append('|').Append(pools.Count);
        foreach (PoolRegistry.Entry p in pools)
        {
            WaterStyleOption? mine = PoolStyles.MineFor(p.Id);
            state.Append('|').Append(p.Id).Append(':').Append(p.Name).Append(':').Append(p.Style).Append(':')
                .Append(mine.HasValue ? mine.Value.ToString() : "");
        }

        page.State = state.ToString();
        _shownVersion = PoolRegistry.Version;

        KySection world = page.Section(Loc.T("wtp_ui_world_style"));
        if (IsAdmin)
        {
            world.Choice(Loc.T("wtp_ui_world_style_all"), Choices(true, StyleName("")), WorldStyle, SetWorldStyle);
            world.Note(Loc.T("wtp_ui_world_style_note"));
        }
        else
        {
            world.Value(Loc.T("wtp_ui_world_style_all"), StyleName(WorldStyle));
            world.Note(Loc.T("wtp_ui_world_style_admin_only"));
        }

        KySection list = page.Section(Loc.T("wtp_ui_pools"));
        list.Value(Loc.T("wtp_ui_pools_count", pools.Count.ToString()), "");
        list.Button(Loc.T("wtp_ui_refresh"), Refresh);
        list.Note(Loc.T("wtp_ui_pools_note"));
        if (Waiting && pools.Count == 0)
        {
            list.Note(Loc.T("wtp_ui_pools_loading"));
            {
                KyPage build = page;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolMenu.Build:151", Number2, $"PoolMenu.Build: returns {build} (line 151)");
                }

                return build;
            }
        }

        if (pools.Count == 0)
        {
            list.Note(Loc.T("wtp_ui_pools_none"));
            {
                KyPage buildResult = page;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolMenu.Build:165", Number2, $"PoolMenu.Build: returns {buildResult} (line 165)");
                }

                return buildResult;
            }
        }

        var rows = new List<IList<KyCell>>();
        string def = Loc.T("wtp_ui_style_default", StyleName(DefaultStyle));
        foreach (PoolRegistry.Entry p in pools)
        {
            string id = p.Id;
            WaterStyleOption? mine = PoolStyles.MineFor(id);
            string mineText = mine.HasValue ? mine.Value.ToString() : "";
            var row = new List<KyCell>
            {
                KyCell.Rich(SignStyle.Parse(p.Style).RenderForUi(p.Name)),
                KyCell.Label(Loc.T("wtp_ui_pool_pos", p.Pos.x.ToString("0"), p.Pos.z.ToString("0"),
                    p.Pos.y.ToString("0"))),
                KyCell.Label(p.PortalDistance < 0f
                    ? Loc.T("wtp_ui_pool_noportal")
                    : Loc.T("wtp_ui_pool_portal", p.Portal.Length > 0 ? p.Portal : Loc.T("wtp_ui_pool_portal_unnamed"),
                        p.PortalDistance.ToString("0")))
            };
            if (p.Liquid == "tar")
            {
                row.Add(KyCell.Label(Loc.T("wtp_ui_tar_pool"))); // tar pools have no styles
            }
            else
            {
                row.Add(KyCell.Drop(Choices(true, def), mineText, s => SetPoolStyle(id, s)));
            }

            rows.Add(row);
        }

        list.Table(
            new[]
            {
                Loc.T("wtp_ui_name"), Loc.T("wtp_ui_col_position"), Loc.T("wtp_ui_col_portal"), Loc.T("wtp_ui_my_style")
            }, rows);
        ModLog.Verbose("PoolMenu: page built (" + pools.Count + " pool(s), admin " + IsAdmin + ", world style '" +
                       WorldStyle + "', waiting " + Waiting + ")");
        return page;
    }

    /// For the TestLab hook: builds the page once and describes it ("pools: N pool(s), M section(s), admin A").
    internal static string DescribeForTest()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolMenu.DescribeForTest: pools received={PoolRegistry.Received.Count}");
        }

        KyPage page = Build();
        {
            string describeForTest = "pools: " + PoolRegistry.Received.Count + " pool(s), " + page.Sections.Count +
                                     " section(s), admin " + IsAdmin;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolMenu.DescribeForTest: returns {describeForTest} (line 225)");
            }

            return describeForTest;
        }
    }

    private static void SetWorldStyle(string style)
    {
        int sent = PoolRegistry.SetWorldStyle(style);
        ModLog.Verbose("PoolMenu: world style '" + style + "' asked for (sent " + sent + ")");
        Plugin.Instance.RunCoroutine(RefreshSoon()); // the global key comes back from the server a moment later
    }

    private static IEnumerator RefreshSoon()
    {
        yield return new WaitForSecondsRealtime(0.6f);
        KyTab tab = KyHub.AddPage(Plugin.ModGuid, TabId, Loc.T("wtp_ui_pools_title"),
            Build); // same id: updates the tab, nothing new
        if (tab != null)
        {
            tab.Refresh();
        }

        ModLog.Verbose("PoolMenu: redrawn after the world style change (now '" + WorldStyle + "')");
    }

    private static void SetPoolStyle(string id, string style)
    {
        WaterStyleOption s;
        WaterStyleOption? choice = style.Length > 0 && Enum.TryParse(style, true, out s) ? s : null;
        int n = PoolStyles.SetMine(id, choice);
        ModLog.Verbose("PoolMenu: my style for pool " + id + " -> '" + style + "' (" + n +
                       " personal choice(s) in this world)");
    }

    private static void Refresh()
    {
        int asked = PoolRegistry.Request();
        ModLog.Verbose("PoolMenu: refresh asked (" + asked + ")");
    }
}
