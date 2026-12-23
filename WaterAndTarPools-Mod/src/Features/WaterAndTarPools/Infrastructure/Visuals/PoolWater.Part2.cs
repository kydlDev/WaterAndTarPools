// PoolWater.Part2.cs - more members of PoolWater (class split: no class over 500 lines)

using System;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;
using WaterAndTarPools.Core;

namespace WaterAndTarPools.Visuals;

internal static partial class PoolWater
{
    private static Material GameWater()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolWater.GameWater", LogSeconds,
                $"PoolWater.GameWater: vanilla material cached={_vanilla != null}");
        }

        if (_vanilla == null && Time.unscaledTime >= _nextSearch)
        {
            _nextSearch = Time.unscaledTime + SearchSeconds;
            _vanilla = BuildVanilla();
            if (_vanilla != null)
            {
                _gen++;
                if (!_skipPreset)
                {
                    // once per fresh copy: the look saved from the live editor
                    // (BepInEx/config/DrainTarPit.WaterLook.txt)
                    WaterLook.Apply(_vanilla);
                }

                _skipPreset = false;
            }
        }

        if (_vanilla != null)
        {
            if (_configuredGen != _gen)
            {
                Configure(_vanilla);
                _configuredGen = _gen;
            }

            {
                Material gameWater = _vanilla;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PoolWater.GameWater:475", LogSeconds,
                        $"PoolWater.GameWater: returns {gameWater} (line 475)");
                }

                return gameWater;
            }
        }

        {
            Material gameWaterResult = _clear;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolWater.GameWater:249", LogSeconds,
                    $"PoolWater.GameWater: returns {gameWaterResult} (line 487)");
            }

            return gameWaterResult;
        }
    }

    // `_WaterTime` is what makes the ripples move; the game only feeds the materials of its own WaterVolumes
    private static void FeedTime()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolWater.FeedTime", LogSeconds,
                $"PoolWater.FeedTime: vanilla cached={_vanilla != null}, frame {Time.frameCount}");
        }

        if (_vanilla == null || Time.frameCount == _timeFrame)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolWater.FeedTime:256", LogSeconds,
                    $"PoolWater.FeedTime: returns (line 508) - when _vanilla == null || Time.frameCount == " +
                    $"_timeFrame: _vanilla={_vanilla}, Time.frameCount={Time.frameCount}, _timeFrame={_timeFrame}");
            }

            return;
        }

        _timeFrame = Time.frameCount;
        float t = Time.time;
        try
        {
            if (FWaterTime != null)
            {
                t = (float)FWaterTime.GetValue(null);
            }
        }
        catch (Exception e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolWater.FeedTime:259", LogSeconds,
                    $"PoolWater.FeedTime: _WaterTime not readable, Time.time used: {e.GetType().FullName}: " +
                    $"{e.Message}");
            }
        }

        _vanilla.SetFloat("_WaterTime", t);
    }

    private static bool Drawable(LiquidVolume v)
    {
        bool water = v != null && v.m_liquidType == LiquidType.Water;
        bool drawable = water && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolWater.Drawable", LogSeconds, $"PoolWater.Drawable: returns {drawable} (v={v})");
        }

        return drawable;
    }

    private static void Tick(LiquidVolume v)
    {
        if (!Drawable(v))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolWater.Tick:543", LogSeconds, $"PoolWater.Tick: returns (line 543) - inputs (v={v})");
            }

            return;
        }

        if (_vanilla == null)
        {
            GameWater(); // keeps looking for the ocean material (every 2 s); finding it redraws all pools
        }

        int g;
        bool fresh = Done.TryGetValue(v, out g) && g == _gen;
        Material mat = fresh ? null : Current(v);
        if (fresh)
        {
            FeedTime(); // ripple time of the ocean copy (once per frame, only when it exists)
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolWater.Tick:562", LogSeconds,
                $"PoolWater.Tick: v={v}, fresh={fresh}, material={mat}");
        }

        if (mat != null)
        {
            Redraw(v, mat);
        }
    }

    private static void Redraw(LiquidVolume v, Material mat)
    {
        if (mat == _vanilla)
        {
            FeedTime();
        }

        Done[v] = _gen;
        ModLog.Verbose("PoolWater: pool " + v.name + " at " + v.transform.position.ToString("0") + " drawn with '" +
                       mat.name + "' (look generation " + _gen + ")");
        ApplyMaterial(v, mat);
    }

    private static void ApplyMaterial(LiquidVolume v, Material mat)
    {
        foreach (Renderer r in v.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer)
            {
                continue;
            }

            var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int i = 0; i < mats.Length; i++)
            {
                mats[i] = mat;
            }

            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolWater.ApplyMaterial", LogSeconds,
                $"PoolWater.ApplyMaterial: pool {v.name} drawn with {mat.name}");
        }
    }
}
