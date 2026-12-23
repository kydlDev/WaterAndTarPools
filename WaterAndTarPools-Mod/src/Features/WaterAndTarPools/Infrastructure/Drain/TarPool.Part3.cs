// TarPool.Part3.cs - more members of TarPool (class split: no class over 500 lines)

using System;
using KydlCore.Common;
using UnityEngine;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Drain;

internal static partial class TarPool
{
    private static bool HostsLiquid(GameObject host)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPool.HostsLiquid(host={host})");
        }

        {
            bool hostsLiquid = host.GetComponent<LiquidVolume>() != null ||
                               host.GetComponent<LiquidSurface>() != null || host.GetComponent<MeshRenderer>() != null;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPool.HostsLiquid: returns {hostsLiquid} (line 445)");
            }

            return hostsLiquid;
        }
    }

    // diagnostics for the next log when nothing was found
    private static void LogCandidates(ZNetScene scene)
    {
        int n = 0;
        foreach (GameObject p in scene.m_prefabs)
        {
            if (p == null)
            {
                continue;
            }

            LiquidVolume lv = p.GetComponentInChildren<LiquidVolume>(true);
            bool tarName = p.name.IndexOf("tar", StringComparison.OrdinalIgnoreCase) >= 0;
            if (lv == null && !tarName)
            {
                continue;
            }

            if (++n > VolumesPerFrame)
            {
                ModLog.Info($"TarPool: ... more candidates not listed (the first 25 of at least {n} were shown)");
                break;
            }

            ModLog.Info("TarPool: candidate '" + p.name + "' LiquidVolume=" +
                        (lv != null ? lv.m_liquidType.ToString() : "none") + " ZNetView=" +
                        (p.GetComponent<ZNetView>() != null));
        }
    }
}
