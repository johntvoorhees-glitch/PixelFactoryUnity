using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;

namespace PixelFactory.Core.Grid
{
    /// <summary>
    /// Visual and biome terrain classifications for grid tiles.
    /// </summary>
    public enum TerrainType
    {
        Grass = 0,
        Meadow = 1,
        Stone = 2,
        CrystalSoil = 3,
        DeepSlate = 4
    }

    /// <summary>
    /// 2D factory world grid holding terrain tiles and regenerating <see cref="ResourceNode"/> instances.
    /// </summary>
    public class TileGrid
    {
        private readonly TerrainType[,] _terrain;
        private readonly Dictionary<GridPos, ResourceNode> _resources;

        public int Width { get; }
        public int Height { get; }
        public GridPos Center => new GridPos(Width / 2, Height / 2);

        public IReadOnlyDictionary<GridPos, ResourceNode> Resources => _resources;

        public TileGrid(int width, int height, TerrainType defaultTerrain = TerrainType.Grass)
        {
            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Grid width must be positive.");
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), "Grid height must be positive.");
            }

            Width = width;
            Height = height;
            _terrain = new TerrainType[width, height];
            _resources = new Dictionary<GridPos, ResourceNode>();

            if (defaultTerrain != TerrainType.Grass)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        _terrain[x, y] = defaultTerrain;
                    }
                }
            }
        }

        public bool InBounds(GridPos pos)
        {
            return pos.X >= 0 && pos.X < Width && pos.Y >= 0 && pos.Y < Height;
        }

        public bool InBounds(int x, int y)
        {
            return x >= 0 && x < Width && y >= 0 && y < Height;
        }

        public TerrainType GetTerrain(GridPos pos)
        {
            if (!InBounds(pos))
            {
                throw new ArgumentOutOfRangeException(nameof(pos), "Position " + pos + " is outside grid bounds (" + Width + "x" + Height + ").");
            }

            return _terrain[pos.X, pos.Y];
        }

        public bool TryGetTerrain(GridPos pos, out TerrainType terrain)
        {
            if (!InBounds(pos))
            {
                terrain = TerrainType.Grass;
                return false;
            }

            terrain = _terrain[pos.X, pos.Y];
            return true;
        }

        public void SetTerrain(GridPos pos, TerrainType terrain)
        {
            if (!InBounds(pos))
            {
                throw new ArgumentOutOfRangeException(nameof(pos), "Position " + pos + " is outside grid bounds (" + Width + "x" + Height + ").");
            }

            _terrain[pos.X, pos.Y] = terrain;
        }

        public ResourceNode GetResource(GridPos pos)
        {
            ResourceNode node;
            return _resources.TryGetValue(pos, out node) ? node : null;
        }

        public bool HasResource(GridPos pos)
        {
            return _resources.ContainsKey(pos);
        }

        public void SetResource(GridPos pos, ResourceNode node)
        {
            if (!InBounds(pos))
            {
                throw new ArgumentOutOfRangeException(nameof(pos), "Position " + pos + " is outside grid bounds (" + Width + "x" + Height + ").");
            }

            if (node == null)
            {
                _resources.Remove(pos);
            }
            else
            {
                _resources[pos] = node;
            }
        }

        public bool RemoveResource(GridPos pos)
        {
            return _resources.Remove(pos);
        }

        /// <summary>
        /// Advances regeneration timers for all depleted resource nodes on the grid.
        /// </summary>
        public void TickResources(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            foreach (ResourceNode node in _resources.Values)
            {
                if (node.IsDepleted)
                {
                    node.TickRegen(deltaTime);
                }
            }
        }

        /// <summary>
        /// Counts how many resource nodes of the specified type exist on the grid.
        /// </summary>
        public int CountResourcesOfType(ResourceType type)
        {
            int count = 0;
            foreach (ResourceNode node in _resources.Values)
            {
                if (node.ResourceType == type)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// Returns all resource nodes matching <paramref name="type"/>.
        /// </summary>
        public List<ResourceNode> GetResourcesOfType(ResourceType type)
        {
            List<ResourceNode> result = new List<ResourceNode>();
            foreach (ResourceNode node in _resources.Values)
            {
                if (node.ResourceType == type)
                {
                    result.Add(node);
                }
            }
            return result;
        }

        /// <summary>
        /// Returns all resource nodes within the specified Manhattan radius of <paramref name="center"/>.
        /// </summary>
        public List<ResourceNode> GetResourcesInRadius(GridPos center, int manhattanRadius)
        {
            List<ResourceNode> result = new List<ResourceNode>();
            foreach (ResourceNode node in _resources.Values)
            {
                if (node.Position.ManhattanDistance(center) <= manhattanRadius)
                {
                    result.Add(node);
                }
            }
            return result;
        }

        /// <summary>
        /// Finds the closest resource node of <paramref name="type"/> to <paramref name="from"/> by Manhattan distance.
        /// </summary>
        public bool TryFindNearestResource(GridPos from, ResourceType type, out ResourceNode nearest, bool includeDepleted = true)
        {
            nearest = null;
            int bestDist = int.MaxValue;

            foreach (ResourceNode node in _resources.Values)
            {
                if (node.ResourceType != type)
                {
                    continue;
                }

                if (!includeDepleted && node.IsDepleted)
                {
                    continue;
                }

                int dist = from.ManhattanDistance(node.Position);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    nearest = node;
                }
            }

            return nearest != null;
        }

        /// <summary>
        /// Returns the set of distinct <see cref="ResourceType"/>s currently present on the grid.
        /// </summary>
        public HashSet<ResourceType> GetPresentResourceTypes()
        {
            HashSet<ResourceType> types = new HashSet<ResourceType>();
            foreach (ResourceNode node in _resources.Values)
            {
                types.Add(node.ResourceType);
            }
            return types;
        }
    }
}
