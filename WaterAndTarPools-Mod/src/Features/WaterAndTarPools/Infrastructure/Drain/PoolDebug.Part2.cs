// PoolDebug.Part2.cs - more members of PoolDebug (class split: no class over 500 lines)

using System;
using KydlCore.Common;
using WaterAndTarPools.Core;
using static DrainTarPit.Drain.TarPits;

namespace WaterAndTarPools.Drain;

internal static partial class PoolDebug
{
    /// The numbers that show a save / reload cycle of the pool: the revision the volume believes it has loaded
    /// (m_lastDataRevision), the ZDO's own revision, and size + checksum of the depth data the game saved in the ZDO
    /// (-1 when it cannot be read).
    internal static void Revisions(LiquidVolume v, out long own, out long zdo, out int savedBytes, out int savedHash)
    {
        own = -1;
        zdo = -1;
        savedBytes = -1;
        savedHash = 0;
        try
        {
            if (FLastRev != null)
            {
                own = Convert.ToInt64(FLastRev.GetValue(v));
            }

            ZNetView nv = Nview(v);
            if (nv == null || !nv.IsValid())
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolDebug.Revisions: returns (line 476) - inputs (v={v})");
                }

                return;
            }

            ZDO z = nv.GetZDO();
            zdo = Convert.ToInt64(z.DataRevision);
            if (FLiquidDataHash == null || MGetBytes == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PoolDebug.Revisions: returns (line 488) - inputs (v={v})");
                }

                return;
            }

            byte[] bytes = MGetBytes.Invoke(z, new object[] { (int)FLiquidDataHash.GetValue(null), null }) as byte[];
            if (bytes == null)
            {
                savedBytes = 0;
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Verbose($"PoolDebug.Revisions: returns (line 501) - inputs (v={v})");
                    }

                    return;
                }
            }

            savedBytes = bytes.Length;
            int h = 17;
            for (int i = 0; i < bytes.Length; i++)
            {
                h = h * Number31 + bytes[i];
            }

            savedHash = h;
        }
        catch (Exception e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("Revisions: " + e.Message);
            }
        }
    }
}
