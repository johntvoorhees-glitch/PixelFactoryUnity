using System;
using System.Collections.Generic;
using UnityEngine;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;

namespace PixelFactory.Unity
{
    /// <summary>
    /// On-demand Resources sprite loader with in-memory caching and crisp procedural
    /// pixel-art fallbacks (FilterMode.Point) if any sprite asset is missing.
    /// </summary>
    public static class SpriteLibrary
    {
        private const int FallbackSize = 16;
        private const float FallbackPixelsPerUnit = 16f;

        private static readonly Dictionary<string, Sprite> SpriteCache =
            new Dictionary<string, Sprite>(StringComparer.Ordinal);

        private static Sprite _solidPixelSprite;

        /// <summary>
        /// Clears all cached sprite references.
        /// </summary>
        public static void ClearCache()
        {
            SpriteCache.Clear();
            _solidPixelSprite = null;
        }

        /// <summary>
        /// Returns a crisp 1x1 white pixel sprite (useful for drop shadows, overlays, and solid fills).
        /// </summary>
        public static Sprite GetSolidPixelSprite()
        {
            if (_solidPixelSprite != null)
            {
                return _solidPixelSprite;
            }

            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();

            _solidPixelSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f),
                1f);
            _solidPixelSprite.name = "Procedural_SolidPixel";
            return _solidPixelSprite;
        }

        /// <summary>
        /// Loads and caches the terrain tile sprite for <paramref name="terrain"/>.
        /// </summary>
        public static Sprite GetTerrainSprite(TerrainType terrain)
        {
            string spriteName;
            Color fallbackPrimary;
            Color fallbackAccent;

            switch (terrain)
            {
                case TerrainType.Grass:
                    spriteName = "terrain_grass";
                    fallbackPrimary = new Color(0.27f, 0.55f, 0.28f, 1f);
                    fallbackAccent = new Color(0.32f, 0.62f, 0.31f, 1f);
                    break;
                case TerrainType.Meadow:
                    spriteName = "terrain_meadow";
                    fallbackPrimary = new Color(0.35f, 0.64f, 0.30f, 1f);
                    fallbackAccent = new Color(0.45f, 0.72f, 0.36f, 1f);
                    break;
                case TerrainType.Stone:
                    spriteName = "terrain_stone";
                    fallbackPrimary = new Color(0.42f, 0.44f, 0.48f, 1f);
                    fallbackAccent = new Color(0.50f, 0.52f, 0.56f, 1f);
                    break;
                case TerrainType.CrystalSoil:
                    spriteName = "terrain_crystal_soil";
                    fallbackPrimary = new Color(0.28f, 0.25f, 0.44f, 1f);
                    fallbackAccent = new Color(0.42f, 0.36f, 0.62f, 1f);
                    break;
                case TerrainType.DeepSlate:
                    spriteName = "terrain_deep_slate";
                    fallbackPrimary = new Color(0.18f, 0.21f, 0.27f, 1f);
                    fallbackAccent = new Color(0.24f, 0.28f, 0.35f, 1f);
                    break;
                default:
                    spriteName = "terrain_grass";
                    fallbackPrimary = new Color(0.30f, 0.52f, 0.30f, 1f);
                    fallbackAccent = new Color(0.36f, 0.58f, 0.36f, 1f);
                    break;
            }

            return LoadOrCreateFallback(
                "Sprites/Terrain/" + spriteName,
                fallbackPrimary,
                fallbackAccent,
                drawBorder: false);
        }

        /// <summary>
        /// Loads and caches the full or depleted resource node sprite for <paramref name="type"/>.
        /// </summary>
        public static Sprite GetResourceSprite(ResourceType type, bool depleted = false)
        {
            string spriteName;
            Color primary = new Color(0.60f, 0.70f, 0.45f, 1f);
            Color secondary = new Color(0.80f, 0.85f, 0.65f, 1f);

            if (ResourceCatalog.TryGet(type, out ResourceDefinition def))
            {
                spriteName = depleted ? def.DepletedSpriteName : def.FullSpriteName;
                if (ColorUtility.TryParseHtmlString(def.PrimaryHexColor, out Color parsedPrimary))
                {
                    primary = parsedPrimary;
                }
                if (ColorUtility.TryParseHtmlString(def.SecondaryHexColor, out Color parsedSecondary))
                {
                    secondary = parsedSecondary;
                }
            }
            else
            {
                string key = type.ToString().ToLowerInvariant();
                spriteName = depleted ? "res_" + key + "_depleted" : "res_" + key;
            }

            if (depleted)
            {
                primary = Color.Lerp(primary, new Color(0.22f, 0.22f, 0.26f, 1f), 0.65f);
                secondary = Color.Lerp(secondary, new Color(0.30f, 0.30f, 0.36f, 1f), 0.65f);
            }

            return LoadOrCreateFallback(
                "Sprites/Resources/" + spriteName,
                primary,
                secondary,
                drawBorder: true);
        }

        /// <summary>
        /// Loads and caches the item icon sprite for canonical snake_case <paramref name="itemId"/>.
        /// </summary>
        public static Sprite GetItemSprite(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return LoadOrCreateFallback(
                    "Sprites/Items/_missing",
                    new Color(0.85f, 0.25f, 0.75f, 1f),
                    Color.white,
                    drawBorder: true);
            }

            string spriteName = itemId;
            Color primary = new Color(0.75f, 0.75f, 0.80f, 1f);
            Color secondary = Color.white;

            if (ItemCatalog.TryGet(itemId, out ItemDefinition itemDef))
            {
                spriteName = itemDef.SpriteName;
                if (ResourceCatalog.TryGet(itemDef.SourceResource, out ResourceDefinition resDef))
                {
                    if (ColorUtility.TryParseHtmlString(resDef.PrimaryHexColor, out Color parsedPrimary))
                    {
                        primary = parsedPrimary;
                    }
                    if (ColorUtility.TryParseHtmlString(resDef.SecondaryHexColor, out Color parsedSecondary))
                    {
                        secondary = parsedSecondary;
                    }
                }
            }

            return LoadOrCreateFallback(
                "Sprites/Items/" + spriteName,
                primary,
                secondary,
                drawBorder: true);
        }

        /// <summary>
        /// Loads and caches the machine tile sprite for <paramref name="type"/>.
        /// When <paramref name="altFrame"/> is true, returns the animated conveyor frame (<c>_f1</c>)
        /// or active processor/harvester frame (<c>_active</c>) if applicable.
        /// </summary>
        public static Sprite GetMachineSprite(MachineType type, bool altFrame = false)
        {
            string baseName;
            Color fallbackPrimary;
            Color fallbackAccent;

            if (MachineCatalog.TryGet(type, out MachineDefinition def))
            {
                baseName = def.SpriteName;
                switch (def.Category)
                {
                    case MachineCategory.Conveyor:
                        fallbackPrimary = new Color(0.32f, 0.36f, 0.44f, 1f);
                        fallbackAccent = new Color(0.95f, 0.76f, 0.22f, 1f);
                        break;
                    case MachineCategory.Processor:
                        fallbackPrimary = new Color(0.38f, 0.48f, 0.62f, 1f);
                        fallbackAccent = new Color(0.30f, 0.86f, 0.95f, 1f);
                        break;
                    case MachineCategory.Harvester:
                        fallbackPrimary = new Color(0.68f, 0.36f, 0.24f, 1f);
                        fallbackAccent = new Color(0.96f, 0.80f, 0.30f, 1f);
                        break;
                    case MachineCategory.Storage:
                    default:
                        fallbackPrimary = new Color(0.46f, 0.38f, 0.28f, 1f);
                        fallbackAccent = new Color(0.86f, 0.72f, 0.42f, 1f);
                        break;
                }
            }
            else
            {
                baseName = "machine_" + type.ToString().ToLowerInvariant();
                fallbackPrimary = new Color(0.50f, 0.50f, 0.55f, 1f);
                fallbackAccent = Color.white;
            }

            string spriteName = baseName;
            if (altFrame)
            {
                switch (type)
                {
                    case MachineType.ConveyorNormal:
                    case MachineType.ConveyorSplitter:
                    case MachineType.ConveyorCombiner:
                    case MachineType.ConveyorCurveLeft:
                    case MachineType.ConveyorCurveRight:
                        spriteName = baseName + "_f1";
                        break;

                    case MachineType.Sawmill:
                    case MachineType.Polisher:
                    case MachineType.Refiner:
                    case MachineType.Drill:
                    case MachineType.Sawblade:
                    case MachineType.RoboticArm:
                        spriteName = baseName + "_active";
                        break;

                    // ConveyorBridge and Storage do not have alternate animation frame files.
                    case MachineType.ConveyorBridge:
                    case MachineType.Storage:
                    default:
                        spriteName = baseName;
                        break;
                }
            }

            return LoadOrCreateFallback(
                "Sprites/Machines/" + spriteName,
                fallbackPrimary,
                fallbackAccent,
                drawBorder: true);
        }

        /// <summary>
        /// Loads and caches a ConveyorBridge component sprite: <c>"entry"</c>, <c>"span"</c>, or <c>"exit"</c>.
        /// </summary>
        public static Sprite GetBridgePartSprite(string part)
        {
            string normalized = string.IsNullOrEmpty(part) ? "span" : part.Trim().ToLowerInvariant();
            string spriteName;

            switch (normalized)
            {
                case "entry":
                    spriteName = "machine_conveyor_bridge_entry";
                    break;
                case "exit":
                    spriteName = "machine_conveyor_bridge_exit";
                    break;
                case "span":
                default:
                    spriteName = "machine_conveyor_bridge_span";
                    break;
            }

            return LoadOrCreateFallback(
                "Sprites/Machines/" + spriteName,
                new Color(0.36f, 0.46f, 0.62f, 1f),
                new Color(0.95f, 0.78f, 0.25f, 1f),
                drawBorder: true);
        }

        /// <summary>
        /// Loads and caches a UI overlay sprite from <c>Sprites/UI/</c> (accepts with or without <c>ui_</c> prefix).
        /// </summary>
        public static Sprite GetUISprite(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return GetSolidPixelSprite();
            }

            string directPath = "Sprites/UI/" + name;
            if (SpriteCache.TryGetValue(directPath, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite loaded = Resources.Load<Sprite>(directPath);
            if (loaded != null)
            {
                SpriteCache[directPath] = loaded;
                return loaded;
            }

            if (!name.StartsWith("ui_", StringComparison.OrdinalIgnoreCase))
            {
                string prefixedPath = "Sprites/UI/ui_" + name;
                if (SpriteCache.TryGetValue(prefixedPath, out Sprite prefixedCached) && prefixedCached != null)
                {
                    SpriteCache[directPath] = prefixedCached;
                    return prefixedCached;
                }

                loaded = Resources.Load<Sprite>(prefixedPath);
                if (loaded != null)
                {
                    SpriteCache[prefixedPath] = loaded;
                    SpriteCache[directPath] = loaded;
                    return loaded;
                }
            }

            Sprite fallback = CreateProceduralFallbackSprite(
                directPath,
                Color.white,
                new Color(0.82f, 0.88f, 0.96f, 1f),
                drawBorder: false);
            SpriteCache[directPath] = fallback;
            return fallback;
        }

        private static Sprite LoadOrCreateFallback(
            string resourcePath,
            Color primaryColor,
            Color accentColor,
            bool drawBorder)
        {
            if (SpriteCache.TryGetValue(resourcePath, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite loaded = Resources.Load<Sprite>(resourcePath);
            if (loaded != null)
            {
                SpriteCache[resourcePath] = loaded;
                return loaded;
            }

            Sprite fallback = CreateProceduralFallbackSprite(resourcePath, primaryColor, accentColor, drawBorder);
            SpriteCache[resourcePath] = fallback;
            return fallback;
        }

        private static Sprite CreateProceduralFallbackSprite(
            string key,
            Color primaryColor,
            Color accentColor,
            bool drawBorder)
        {
            Texture2D tex = new Texture2D(FallbackSize, FallbackSize, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color borderColor = new Color(
                primaryColor.r * 0.35f,
                primaryColor.g * 0.35f,
                primaryColor.b * 0.35f,
                1f);

            for (int y = 0; y < FallbackSize; y++)
            {
                for (int x = 0; x < FallbackSize; x++)
                {
                    bool isBorder = drawBorder &&
                                    (x == 0 || y == 0 || x == FallbackSize - 1 || y == FallbackSize - 1);
                    if (isBorder)
                    {
                        tex.SetPixel(x, y, borderColor);
                    }
                    else if (((x + y) & 3) == 0)
                    {
                        tex.SetPixel(x, y, accentColor);
                    }
                    else
                    {
                        tex.SetPixel(x, y, primaryColor);
                    }
                }
            }

            tex.Apply();

            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, FallbackSize, FallbackSize),
                new Vector2(0.5f, 0.5f),
                FallbackPixelsPerUnit);
            sprite.name = "Fallback_" + key;
            return sprite;
        }
    }
}
