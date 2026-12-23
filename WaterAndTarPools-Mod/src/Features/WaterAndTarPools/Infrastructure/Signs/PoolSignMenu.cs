// PoolSignMenu.cs - T-023: the pool sign menu in the game. The window itself is SignMenuView (Unity ...

using System;
using System.Collections.Generic;
using System.Linq;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using UnityEngine;
using WaterAndTarPools.Ui;

namespace WaterAndTarPools.Signs;

/// <summary>
///     T-023: the pool sign menu in the game. The window itself is SignMenuView (Unity project, Assets/DTP_UI/Runtime,
///     previewed there); this is its host: game text (Loc), the fonts loaded in the game, the preview on the sign,
///     saving into the world, the preferred-style file. While it is open the character does not move (UiInputLock).
///     Escape, X, Cancel or walking 6 m away close it without saving.
/// </summary>
internal sealed class PoolSignMenu : ISignMenuHost
{
    private const double LogSeconds = 2d;

    private const string WindowId = "poolsign";
    private const float MaxDistance = 6f;
    private static PoolSignMenu _open;

    private readonly PoolSign _sign;
    private SignMenuView _view;
    private KyWindow _window;

    private PoolSignMenu(PoolSign sign)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSignMenu.PoolSignMenu(sign={sign})");
        }

        _sign = sign;
    }

    internal static bool IsOpen => _open != null;

    // --- ISignMenuHost
    // -------------------------------------------------------------------------------------------------
    public string T(string key, params string[] args)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSignMenu.T", LogSeconds, $"PoolSignMenu.T(key={key})");
        }

        return Loc.T(key, args);
    }

    public IList<string> Fonts()
    {
        var names = KyFonts.Names().ToList();
        ModLog.Verbose($"Fonts: returns {names.Count}");
        return names;
    }

    public int MaxLetters => PoolSign.MaxName;

    public void Preview(string name, SignStyle style)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSignMenu.Preview", LogSeconds, $"PoolSignMenu.Preview(name={name}, style={style})");
        }

        if (_sign != null)
        {
            _sign.Preview(name, style);
        }
    }

    public int SavePreferred(SignStyle style)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSignMenu.SavePreferred", LogSeconds, $"PoolSignMenu.SavePreferred(style={style})");
        }

        return SignPrefs.Save(style);
    }

    public SignStyle LoadPreferred()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSignMenu.LoadPreferred(): tick={Environment.TickCount}");
        }

        return SignPrefs.Load();
    }

    public void Save(string name, SignStyle style)
    {
        if (_sign == null)
        {
            Close("sign gone before save");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolSignMenu.Save:77", LogSeconds,
                        $"PoolSignMenu.Save: returns (line 76) - inputs (name={name}, style={style})");
                }

                return;
            }
        }

        string stored = _sign.Save(name, style);
        ModLog.Verbose("PoolSignMenu: saved as '" + stored + "'");
        Close("saved");
    }

    /// Closes without saving: the sign shows its stored look again.
    public void Close(string why)
    {
        if (_window != null)
        {
            _window.Close();
        }
        else
        {
            Closed();
        }

        ModLog.Verbose("PoolSignMenu: closed (" + why + ")");
    }

    /// Closes the menu if it is open (T-068: the mod was switched off). Returns 1 when a menu was closed.
    internal static int Shut(string why)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSignMenu.Shut", LogSeconds, $"PoolSignMenu.Shut(why={why})");
        }

        if (_open == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolSignMenu.Shut:37", LogSeconds,
                    $"PoolSignMenu.Shut: returns 0 (line 116) - inputs (why={why})");
            }

            return 0;
        }

        _open.Close(why);
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolSignMenu.Shut:39", LogSeconds,
                    $"PoolSignMenu.Shut: returns 1 (line 127) - inputs (why={why})");
            }

            return 1;
        }
    }

    /// Opens the menu for `sign`. Returns 1 when it is open, 0 when UI Toolkit is not available (logged).
    internal static int Open(PoolSign sign)
    {
        if (sign == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolSignMenu.Open: returns 0 (line 141) - inputs (sign={sign})");
            }

            return 0;
        }

        if (_open != null)
        {
            _open.Close("another sign opened");
        }

        var m = new PoolSignMenu(sign);
        m._view = new SignMenuView(m, sign.SignName, sign.Style);
        m._window = KyUi.Open(Plugin.ModGuid, WindowId, m._view.Window, () => m.Closed());
        if (m._window == null)
        {
            ModLog.Warn(
                $"PoolSignMenu.Open: the window for '{sign.SignName}' could not be opened (UI not available), " +
                $"returns 0");
            return 0;
        }

        _open = m;
        ModLog.Verbose("PoolSignMenu: opened for '" + sign.SignName + "' (pool " + sign.PoolLabel() + ")");
        return 1;
    }

    /// Called every frame (Plugin.Update): Escape closes, so does walking away or the sign being removed.
    internal static void Tick()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSignMenu.Tick", LogSeconds, $"PoolSignMenu.Tick: menu open={_open != null}");
        }

        PoolSignMenu m = _open;
        if (m == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolSignMenu.Tick:61", LogSeconds,
                    $"PoolSignMenu.Tick: returns (line 182) - when m == null: m={m}");
            }

            return;
        }

        if (m._sign == null)
        {
            m.Close("the sign was removed");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolSignMenu.Tick:62", LogSeconds,
                        $"PoolSignMenu.Tick: returns (line 195) - when m._sign == null: m._sign={m._sign}");
                }

                return;
            }
        }

        Player p = Player.m_localPlayer;
        if (p == null || Vector3.Distance(p.transform.position, m._sign.transform.position) > MaxDistance)
        {
            m.Close("walked away / no player");
        }
    }

    /// The window is gone (Escape, X, Cancel, saved, walked away): the sign shows its stored look again.
    private void Closed()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSignMenu.Closed", LogSeconds, $"PoolSignMenu.Closed: sign present={_sign != null}");
        }

        if (_sign != null)
        {
            _sign.EndPreview();
        }

        _view = null;
        _window = null;
        Release(this);
    }

    private static void Release(PoolSignMenu menu)
    {
        bool mine = _open == menu;
        if (mine)
        {
            _open = null;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolSignMenu.Release", LogSeconds, $"PoolSignMenu.Release: released={mine}");
        }
    }
}
