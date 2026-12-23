using System;
using PixelFactory.Core.Data;

namespace PixelFactory.Core.Grid
{
    /// <summary>
    /// Represents a harvestable, permanently regenerating resource node fixed to a single grid tile.
    /// When HP drops to 0 or below, the node becomes depleted, yields raw items, and regenerates
    /// back to full HP at the exact same <see cref="Position"/> after <see cref="RegenDuration"/> seconds.
    /// </summary>
    public class ResourceNode
    {
        public GridPos Position { get; }
        public ResourceType ResourceType { get; }

        public float CurrentHp { get; private set; }
        public float MaxHp { get; private set; }
        public bool IsDepleted { get; private set; }
        public float RegenTimer { get; private set; }
        public float RegenDuration { get; private set; }
        public int BaseYield { get; private set; }

        /// <summary>
        /// Regeneration progress in [0, 1] while depleted, or 1 when intact and harvestable.
        /// </summary>
        public float RegenProgress
        {
            get
            {
                if (!IsDepleted)
                {
                    return 1f;
                }

                if (RegenDuration <= 0f)
                {
                    return 1f;
                }

                float progress = RegenTimer / RegenDuration;
                if (progress < 0f) return 0f;
                if (progress > 1f) return 1f;
                return progress;
            }
        }

        /// <summary>
        /// Remaining health fraction in [0, 1].
        /// </summary>
        public float HpProgress
        {
            get
            {
                if (MaxHp <= 0f)
                {
                    return 0f;
                }

                float progress = CurrentHp / MaxHp;
                if (progress < 0f) return 0f;
                if (progress > 1f) return 1f;
                return progress;
            }
        }

        /// <summary>
        /// Creates a new full-health resource node using stats from <see cref="ResourceCatalog"/>.
        /// Harder materials automatically receive higher <see cref="MaxHp"/> and longer <see cref="RegenDuration"/>.
        /// </summary>
        public ResourceNode(GridPos position, ResourceType resourceType)
        {
            ResourceDefinition def = ResourceCatalog.Get(resourceType);
            if (def == null)
            {
                throw new ArgumentException("Unknown ResourceType: " + resourceType, nameof(resourceType));
            }

            Position = position;
            ResourceType = resourceType;
            MaxHp = def.MaxHp;
            CurrentHp = def.MaxHp;
            IsDepleted = false;
            RegenTimer = 0f;
            RegenDuration = def.RegenDurationSeconds;
            BaseYield = def.BaseYield > 0 ? def.BaseYield : 1;
        }

        /// <summary>
        /// Creates a resource node with explicit stats (useful for custom setups or unit testing).
        /// </summary>
        public ResourceNode(GridPos position, ResourceType resourceType, float maxHp, float regenDuration, int baseYield = 1)
        {
            if (maxHp <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHp), "MaxHp must be positive.");
            }

            if (regenDuration < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(regenDuration), "RegenDuration cannot be negative.");
            }

            Position = position;
            ResourceType = resourceType;
            MaxHp = maxHp;
            CurrentHp = maxHp;
            IsDepleted = false;
            RegenTimer = 0f;
            RegenDuration = regenDuration;
            BaseYield = baseYield > 0 ? baseYield : 1;
        }

        /// <summary>
        /// Applies harvesting damage to this node.
        /// If HP reaches 0 or below, the node becomes depleted, resets <see cref="RegenTimer"/> to 0,
        /// outputs the base raw item yield in <paramref name="harvestedCount"/>, and returns true.
        /// </summary>
        public bool ApplyDamage(float damage, out int harvestedCount)
        {
            harvestedCount = 0;

            if (IsDepleted || damage <= 0f)
            {
                return false;
            }

            CurrentHp -= damage;
            if (CurrentHp <= 0f)
            {
                CurrentHp = 0f;
                IsDepleted = true;
                RegenTimer = 0f;
                harvestedCount = BaseYield;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Advances regeneration while depleted. Once <see cref="RegenTimer"/> reaches
        /// <see cref="RegenDuration"/>, restores full HP at this exact tile.
        /// </summary>
        public void TickRegen(float deltaTime)
        {
            if (!IsDepleted || deltaTime <= 0f)
            {
                return;
            }

            RegenTimer += deltaTime;
            if (RegenTimer >= RegenDuration)
            {
                IsDepleted = false;
                CurrentHp = MaxHp;
                RegenTimer = 0f;
            }
        }

        /// <summary>
        /// Restores saved runtime state (used by persistence/deserialization).
        /// </summary>
        public void RestoreState(float currentHp, bool isDepleted, float regenTimer)
        {
            IsDepleted = isDepleted;
            if (isDepleted)
            {
                CurrentHp = 0f;
                RegenTimer = Math.Max(0f, Math.Min(regenTimer, RegenDuration));
            }
            else
            {
                CurrentHp = Math.Max(0f, Math.Min(currentHp, MaxHp));
                RegenTimer = 0f;
            }
        }
    }
}
