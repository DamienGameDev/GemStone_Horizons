using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A gem actor belongs to a particular gem, not to a fixed cell.
// MatchThreeBoard remains the sole authority for matches, abilities and gravity.
public sealed class PhysicalGemBoardView
{
    public sealed class Actor
    {
        internal GameObject Root;
        internal GameObject Model;
        internal Renderer[] Renderers;
        internal MeshRenderer[] OverlayRenderers;
        internal Material OverlayMaterial;
        internal int PoolIndex;
        internal float Diameter;
        internal Vector2 Coordinate;
        internal float Scale = 1f;
        internal bool InUse;
        internal GemSpecial Special;
    }

    private readonly RectTransform grid;
    private readonly Transform root;
    private readonly GameObject[] prefabs;
    private readonly Stack<Actor>[] pools;
    private readonly List<Actor> allActors = new();
    private readonly Material horizontal, vertical, ripple;
    private readonly int columns, rows, layer;
    private readonly float fill;
    private Vector2 lastSize;

    public PhysicalGemBoardView(RectTransform grid, GameObject[] gemPrefabs, GameObject jokerPrefab,
        int columns, int rows, int layer, float fill, Material horizontal, Material vertical, Material ripple)
    {
        if (gemPrefabs == null || gemPrefabs.Length != MatchThreeBoard.GemTypeCount)
            throw new ArgumentException("Assign seven regular gem prefabs in GemType order.");
        this.grid = grid;
        this.columns = columns;
        this.rows = rows;
        this.layer = layer;
        this.fill = fill;
        this.horizontal = horizontal;
        this.vertical = vertical;
        this.ripple = ripple;
        prefabs = new GameObject[MatchThreeBoard.GemTypeCount + 1];
        Array.Copy(gemPrefabs, prefabs, gemPrefabs.Length);
        prefabs[MatchThreeBoard.GemTypeCount] = jokerPrefab;
        foreach (var prefab in prefabs)
            if (prefab == null || prefab.GetComponentInChildren<Renderer>(true) == null)
                throw new ArgumentException("Every regular gem and the Joker need a mesh prefab.");

        pools = new Stack<Actor>[prefabs.Length];
        for (int i = 0; i < pools.Length; i++) pools[i] = new Stack<Actor>();
        root = new GameObject("Physical Gem Actors").transform;
        root.SetParent(grid, false);
        root.gameObject.layer = layer;
    }

    private static int IndexFor(MatchThreeBoard.Gem gem) =>
        gem.Special == GemSpecial.Joker ? MatchThreeBoard.GemTypeCount : (int)gem.Type;

    public Actor Acquire(MatchThreeBoard.Gem gem, Vector2 coordinate)
    {
        int index = IndexFor(gem);
        Actor actor = pools[index].Count > 0 ? pools[index].Pop() : Create(index);
        actor.InUse = true;
        actor.Coordinate = coordinate;
        actor.Scale = 1f;
        SetSpecial(actor, gem.Special);
        Layout(actor);
        actor.Root.SetActive(true);
        return actor;
    }

    private Actor Create(int index)
    {
        var container = new GameObject(prefabs[index].name + " (Actor)");
        container.transform.SetParent(root, false);
        container.SetActive(false);
        GameObject model = UnityEngine.Object.Instantiate(prefabs[index], container.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.SetActive(true);

        foreach (Transform child in container.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = layer;
        foreach (Collider collider in container.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (Rigidbody body in container.GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.detectCollisions = false;
        }

        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = default;
        bool hasBounds = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // Transform all local bounding-box corners into the actor's space.
            Bounds b = renderer.localBounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 local = new Vector3(
                    (corner & 1) == 0 ? b.min.x : b.max.x,
                    (corner & 2) == 0 ? b.min.y : b.max.y,
                    (corner & 4) == 0 ? b.min.z : b.max.z);
                Vector3 point = container.transform.InverseTransformPoint(renderer.transform.TransformPoint(local));
                if (!hasBounds) { bounds = new Bounds(point, Vector3.zero); hasBounds = true; }
                else bounds.Encapsulate(point);
            }
        }
        model.transform.localPosition -= bounds.center;

        var actor = new Actor
        {
            Root = container, Model = model, Renderers = renderers,
            PoolIndex = index, Diameter = Mathf.Max(0.001f, bounds.size.x, bounds.size.y, bounds.size.z)
        };
        allActors.Add(actor);
        return actor;
    }

    private void SetSpecial(Actor actor, GemSpecial special)
    {
        actor.Special = special;
        Material effect = special switch
        {
            GemSpecial.HorizontalStrip => horizontal,
            GemSpecial.VerticalStrip => vertical,
            GemSpecial.Ripple => ripple,
            // The Joker prefab already has its own rainbow material.
            _ => null
        };

        // Base renderers always retain their original sharedMaterials.
        // A second, transparent mesh renderer is created only when necessary.
        if (actor.OverlayMaterial == effect) return;
        actor.OverlayMaterial = effect;

        if (effect != null && actor.OverlayRenderers == null)
            CreateOverlays(actor);
        if (actor.OverlayRenderers == null) return;

        for (int i = 0; i < actor.OverlayRenderers.Length; i++)
        {
            MeshRenderer overlay = actor.OverlayRenderers[i];
            if (overlay == null) continue;

            if (effect == null)
            {
                overlay.enabled = false;
                continue;
            }

            Mesh mesh = overlay.GetComponent<MeshFilter>().sharedMesh;
            // Assign an effect material for each submesh, not just the last one.
            var slots = new Material[mesh.subMeshCount];
            for (int j = 0; j < slots.Length; j++) slots[j] = effect;
            overlay.sharedMaterials = slots;
        }
    }

    private void CreateOverlays(Actor actor)
    {
        actor.OverlayRenderers = new MeshRenderer[actor.Renderers.Length];
        for (int i = 0; i < actor.Renderers.Length; i++)
        {
            if (actor.Renderers[i] is not MeshRenderer source) continue;
            MeshFilter sourceFilter = source.GetComponent<MeshFilter>();
            if (sourceFilter == null || sourceFilter.sharedMesh == null) continue;

            // Reuse the same mesh asset and inherit every transform, including GemSpin.
            var overlayObject = new GameObject("Ability Overlay");
            overlayObject.layer = layer;
            overlayObject.transform.SetParent(source.transform, false);
            var filter = overlayObject.AddComponent<MeshFilter>();
            filter.sharedMesh = sourceFilter.sharedMesh;

            var overlay = overlayObject.AddComponent<MeshRenderer>();
            overlay.shadowCastingMode = ShadowCastingMode.Off;
            overlay.receiveShadows = false;
            overlay.lightProbeUsage = LightProbeUsage.Off;
            overlay.reflectionProbeUsage = ReflectionProbeUsage.Off;
            overlay.enabled = false;
            actor.OverlayRenderers[i] = overlay;
        }
    }

    public Actor UpdateGem(Actor actor, MatchThreeBoard.Gem gem, Vector2 coordinate)
    {
        if (actor == null || actor.PoolIndex != IndexFor(gem))
        {
            Release(actor);
            return Acquire(gem, coordinate);
        }
        if (actor.Special != gem.Special) SetSpecial(actor, gem.Special);
        SetPosition(actor, coordinate);
        return actor;
    }

    public void SetPosition(Actor actor, Vector2 coordinate)
    {
        if (actor == null) return;
        actor.Coordinate = coordinate;
        Layout(actor);
    }

    public void SetScale(Actor actor, float scale)
    {
        if (actor == null) return;
        actor.Scale = scale;
        Layout(actor);
    }

    private void Layout(Actor actor)
    {
        Rect rect = grid.rect;
        float width = rect.width / columns, height = rect.height / rows;
        float size = Mathf.Min(width, height);
        actor.Root.transform.localPosition = new Vector3(
            rect.xMin + (actor.Coordinate.x + 0.5f) * width,
            rect.yMin + (actor.Coordinate.y + 0.5f) * height,
            -size * 0.85f);
        float entry = Mathf.Clamp01((rows - 0.5f - actor.Coordinate.y) * 2f);
        float scale = size * fill / actor.Diameter * actor.Scale * entry;
        actor.Root.transform.localScale = Vector3.one * scale;

        // Meshes are outside uGUI clipping. Fade new actors in by scaling as their centres
        // enter the playable board (keeps them from overlapping the HUD).
        bool visible = actor.Coordinate.y >= 0 && entry > 0f;
        foreach (Renderer renderer in actor.Renderers)
            if (renderer.enabled != visible) renderer.enabled = visible;

        if (actor.OverlayRenderers != null)
        {
            bool showEffect = visible && actor.OverlayMaterial != null;
            foreach (MeshRenderer overlay in actor.OverlayRenderers)
                if (overlay != null && overlay.enabled != showEffect) overlay.enabled = showEffect;
        }
    }

    public void RelayoutIfNeeded()
    {
        Vector2 size = grid.rect.size;
        if (size == lastSize) return;
        lastSize = size;
        foreach (Actor actor in allActors)
            if (actor.InUse) Layout(actor);
    }

    public void Release(Actor actor)
    {
        if (actor == null || !actor.InUse) return;
        actor.InUse = false;
        actor.Root.SetActive(false);
        pools[actor.PoolIndex].Push(actor);
    }

    public void ReleaseAll()
    {
        foreach (Actor actor in allActors) Release(actor);
    }

    public void SetVisible(bool visible) => root.gameObject.SetActive(visible);
}
