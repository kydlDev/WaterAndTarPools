// PoolSignPiece.cs - T-023 (user: "a 1 leg sign post which could be built on top of the pool ... a new sign ...

using System;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using UnityEngine;
using WaterAndTarPools.Core;
using Object = UnityEngine.Object;

namespace WaterAndTarPools.Signs;

/// <summary>
///     T-023 (user: "a 1 leg sign post which could be built on top of the pool ... a new sign model, not the one used
///     in game, although it can look the same way"): the piece DTP_PoolSign = the game's sign board (cloned, its Sign
///     component replaced by PoolSign) lifted onto one wooden post (the mesh of the game's wood_pole). Made at runtime
///     from the game's own prefabs, so it looks like the game's sign.
/// </summary>
internal static class PoolSignPiece
{
    private const float MinHalfHeight = 0.05f;

    private const float HalfHeight = 0.5f;
    private const int PositionColumn = 3;
    private const int BoxCorners = 8;
    private const float UsualHalfHeight = 0.275f;
    private const float MaxHalfHeight = 0.6f;

    internal const string PrefabName = "DTP_PoolSign";
    private const float PostHeight = 1.4f; // ground to the bottom of the board
    private const float PostWidth = 0.11f;

    internal static void Register()
    {
        try
        {
            GameObject prefab = KyPrefabs.Clone(PrefabName, "sign");
            if (prefab == null)
            {
                ModLog.Error(
                    $"PoolSignPiece.Register: the game's 'sign' prefab was not found (clone {PrefabName}) - no pool " +
                    $"sign");
                return;
            }

            Sign vanilla = prefab.GetComponent<Sign>();
            if (vanilla != null)
            {
                Object.DestroyImmediate(vanilla);
            }

            prefab.AddComponent<PoolSign>();

            float boardHalf = BoardHalfHeight(prefab);
            float lift = PostHeight + boardHalf;
            foreach (Transform child in prefab.transform)
            {
                child.localPosition += Vector3.up * lift;
            }

            AddPost(prefab, lift);

            Piece piece = prefab.GetComponent<Piece>();
            if (piece != null)
            {
                piece.m_groundOnly = false;
                piece.m_notOnFloor = false;
                piece.m_onlyInTeleportArea = false;
                piece.m_noInWater = false;
                piece.m_canRotate = true;
                piece.m_name = Loc.Token("wtp_piece_sign");
                piece.m_description = Loc.Token("wtp_piece_sign_desc");
            }

            // KydlCore 1.2.0: adds the prefab to the game, puts the piece into the Hammer's KY-Items category (T-66:
            // the user's own build menu category) and fills the requirements
            var contribution = new KyContribution
            {
                Id = "waterandtarpools:" + PrefabName,
                ModGuid = Plugin.ModGuid,
                DisplayName = Loc.Token("wtp_piece_sign"),
                Prefab = prefab,
                Kind = KyKind.Piece,
                Recipe = new KyRecipe { Resources = new[] { new KyResource("Wood", 3), new KyResource("Coal", 1) } },
                RegisterInGame = true
            };
            // KydlCore 1.3.0: the recipe (station, level, amount, ingredients) is a setting the server decides; the
            // values above are its defaults
            bool recipeBound = KyRecipeConfig.Bind(Plugin.Instance.Config, ModSync.Sync, contribution,
                "Recipe - Pool sign");
            ModLog.Verbose("PoolSignPiece.Register: recipe is a setting: " + recipeBound);
            KyResult added = KyItems.Contribute(contribution);
            if (!added.Accepted)
            {
                ModLog.Warn("PoolSignPiece: KyItems did not accept " + PrefabName + ": " + added.Reason);
                return;
            }

            // the recipe settings were bound after the plugin's own registration: their texts join the translation
            // table
            ModLog.Verbose("PoolSignPiece.Register: " + KyConfigText.Register(Plugin.Instance.Config) +
                           " config text(s) registered");
            ModLog.Info("Registered piece " + PrefabName + " (board half height " + boardHalf.ToString("0.00") +
                        " m, lifted " + lift.ToString("0.00") + " m, post " + PostHeight + " m)");
        }
        catch (Exception e)
        {
            ModLog.Error("PoolSignPiece: registering the pool sign failed: " + e);
        }
    }

    /// Half the board's height, measured from the meshes in the prefab's own space (renderer bounds are empty on a
    /// prefab that was never spawned). The game's sign is 0.55 m high with its pivot in the middle; 0.275 when nothing
    /// is found.
    private static float BoardHalfHeight(GameObject prefab)
    {
        Bounds b;
        int n = MeshBounds(prefab.transform, prefab.transform, out b);
        if (n == 0 || b.extents.y < MinHalfHeight || b.extents.y > MaxHalfHeight)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("PoolSignPiece: board size not usable (" + n + " mesh(es), " + b.size.ToString("0.00") +
                            " m), 0.55 m assumed");
            }

            return UsualHalfHeight;
        }

        ModLog.Verbose("PoolSignPiece: board " + b.size.ToString("0.00") + " m from " + n + " mesh(es), centre " +
                       b.center.ToString("0.00"));
        return b.extents.y;
    }

    /// Bounds of every mesh under `under`, in the space of `space`. Returns the number of meshes measured.
    private static int MeshBounds(Transform under, Transform space, out Bounds b)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSignPiece.MeshBounds(under={under}, space={space})");
        }

        b = new Bounds();
        int n = 0;
        foreach (MeshFilter mf in under.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null)
            {
                continue;
            }

            Bounds one = Corners(mf.sharedMesh.bounds, space.worldToLocalMatrix * mf.transform.localToWorldMatrix);
            if (n == 0)
            {
                b = one;
            }
            else
            {
                b.Encapsulate(one);
            }

            n++;
        }

        {
            int meshBounds = n;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolSignPiece.MeshBounds: returns {meshBounds} (line 89)");
            }

            return meshBounds;
        }
    }

    private static Bounds Corners(Bounds mb, Matrix4x4 m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSignPiece.Corners(mb={mb}, m={m})");
        }

        var r = new Bounds(m.MultiplyPoint3x4(mb.min), Vector3.zero);
        for (int i = 0; i < BoxCorners; i++)
        {
            var p = new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x, (i & 2) == 0 ? mb.min.y : mb.max.y,
                (i & 4) == 0 ? mb.min.z : mb.max.z);
            r.Encapsulate(m.MultiplyPoint3x4(p));
        }

        {
            Bounds corners = r;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PoolSignPiece.Corners: returns {corners} (line 101)");
            }

            return corners;
        }
    }

    /// The post: the tallest mesh of the game's wood_pole (its log; the snow cap and the broken version are skipped),
    /// copied with its own rotation / scale and then fitted to PostWidth x `top`, standing on the ground under the
    /// board. Box collider for hits / hover.
    private static void AddPost(GameObject prefab, float top)
    {
        var post = new GameObject("post");
        post.transform.SetParent(prefab.transform, false);
        post.layer = prefab.layer;
        var fit = new GameObject("post_fit");
        fit.transform.SetParent(post.transform, false);
        fit.layer = prefab.layer;

        GameObject pole = KyPrefabs.Get("wood_pole");
        MeshFilter best = TallestPoleMesh(pole);
        if (best != null)
        {
            CopyPoleMesh(prefab, fit, pole, best);
        }
        else
        {
            AddBoxPost(prefab, fit, pole);
        }

        Bounds raw;
        MeshBounds(fit.transform, fit.transform, out raw);
        var scale = new Vector3(PostWidth / Mathf.Max(0.01f, raw.size.x), top / Mathf.Max(0.01f, raw.size.y),
            PostWidth / Mathf.Max(0.01f, raw.size.z));
        fit.transform.localScale = scale;
        fit.transform.localPosition = new Vector3(-raw.center.x * scale.x, top * HalfHeight - raw.center.y * scale.y,
            -raw.center.z * scale.z);
        ModLog.Verbose("PoolSignPiece: post from " +
                       (best != null ? "wood_pole mesh '" + best.sharedMesh.name + "'" : "a box") + ", raw " +
                       raw.size.ToString("0.00") + " m, fitted to " + PostWidth + " x " + top.ToString("0.00") + " m");

        BoxCollider col = post.AddComponent<BoxCollider>();
        col.size = new Vector3(PostWidth, top, PostWidth);
        col.center = new Vector3(0f, top * HalfHeight, 0f);
    }

    /// The tallest mesh of the pole prefab (its log; the worn / broken versions are skipped); null when none.
    private static MeshFilter TallestPoleMesh(GameObject pole)
    {
        MeshFilter best = null;
        float bestH = 0f;
        MeshFilter[] all = pole != null ? pole.GetComponentsInChildren<MeshFilter>(true) : new MeshFilter[0];
        foreach (MeshFilter mf in all)
        {
            bool usable = mf.sharedMesh != null && !mf.name.ToLowerInvariant().Contains("worn") &&
                          mf.GetComponent<MeshRenderer>() != null;
            float h = usable
                ? Corners(mf.sharedMesh.bounds, pole.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix)
                    .size.y
                : 0f;
            if (h > bestH)
            {
                bestH = h;
                best = mf;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSignPiece.TallestPoleMesh: returns {best} (height={bestH}, meshes={all.Length})");
        }

        return best;
    }

    /// Copies the pole's mesh `best` under `fit` with its own rotation / scale.
    private static void CopyPoleMesh(GameObject prefab, GameObject fit, GameObject pole, MeshFilter best)
    {
        var copy = new GameObject("post_mesh");
        copy.layer = prefab.layer;
        copy.transform.SetParent(fit.transform, false);
        Matrix4x4 rel = pole.transform.worldToLocalMatrix * best.transform.localToWorldMatrix;
        copy.transform.localPosition = rel.GetColumn(PositionColumn);
        copy.transform.localRotation = Quaternion.Inverse(pole.transform.rotation) * best.transform.rotation;
        copy.transform.localScale = best.transform.lossyScale;
        copy.AddComponent<MeshFilter>().sharedMesh = best.sharedMesh;
        copy.AddComponent<MeshRenderer>().sharedMaterials = best.GetComponent<MeshRenderer>().sharedMaterials;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PoolSignPiece.CopyPoleMesh: copied {best.sharedMesh.name} " +
                           $"(position={rel.GetColumn(PositionColumn)})");
        }
    }

    /// No pole mesh: the post is a box with the board's material.
    private static void AddBoxPost(GameObject prefab, GameObject fit, GameObject pole)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(cube.GetComponent<Collider>());
        cube.name = "post_mesh";
        cube.layer = prefab.layer;
        cube.transform.SetParent(fit.transform, false);
        MeshRenderer boardR = prefab.GetComponentInChildren<MeshRenderer>(true);
        if (boardR != null)
        {
            cube.GetComponent<MeshRenderer>().sharedMaterials = boardR.sharedMaterials;
        }

        ModLog.Warn("PoolSignPiece: wood_pole mesh not found" + (pole == null ? " (no wood_pole prefab)" : "") +
                    ", the post is a box with the board's material");
    }
}
