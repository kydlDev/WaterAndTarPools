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
            ZDO z = nv != null && nv.IsValid() ? nv.GetZDO() : null;
            if (z != null)
            {
                zdo = Convert.ToInt64(z.DataRevision);
                ReadSaved(z, out savedBytes, out savedHash);
            }

            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolDebug.Revisions: own={own}, zdo={zdo}, bytes={savedBytes}, hash={savedHash}");
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("Revisions: " + e.GetType().Name + ": " + e.Message);
        }
    }

    private static void ReadSaved(ZDO z, out int savedBytes, out int savedHash)
    {
        savedBytes = -1;
        savedHash = 0;
        if (FLiquidDataHash != null && MGetBytes != null)
        {
            byte[] bytes = MGetBytes.Invoke(z, new object[] { (int)FLiquidDataHash.GetValue(null), null }) as byte[];
            savedBytes = bytes != null ? bytes.Length : 0;
            savedHash = bytes != null ? HashOf(bytes) : 0;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.ReadSaved: bytes={savedBytes}, hash={savedHash}");
        }
    }

    private static int HashOf(byte[] bytes)
    {
        int h = 17;
        for (int i = 0; i < bytes.Length; i++)
        {
            h = h * HashFactor + bytes[i];
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolDebug.HashOf: returns {h} (length={bytes.Length})");
        }

        return h;
    }
}
