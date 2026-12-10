namespace FarmBeware.Player.Core
{
    public enum EquipmentAttackKind : byte
    {
        Light = 0,
        Heavy = 1,
        HeavyFinisher = 2,
        HeavyChain = 3,
        Dash = 4,
        Skill = 5
    }

    public readonly struct EquipmentUseContext
    {
        public readonly EquippedWeaponDescriptor Weapon;
        public readonly EquipmentAttackKind Kind;
        public readonly float StaminaCost;
        public readonly bool IsRiposte;
        public readonly bool AllowBareHands;
        public readonly int ComboIndex;
        public readonly int HeavyComboIndex;
        public readonly bool Is360;
        public readonly float RangeOverride;
        public readonly bool IsFinisher;

        public EquipmentUseContext(
            in EquippedWeaponDescriptor weapon,
            EquipmentAttackKind kind,
            float staminaCost,
            bool isRiposte,
            bool allowBareHands,
            int comboIndex,
            int heavyComboIndex,
            bool is360,
            float rangeOverride,
            bool isFinisher)
        {
            Weapon = weapon;
            Kind = kind;
            StaminaCost = staminaCost;
            IsRiposte = isRiposte;
            AllowBareHands = allowBareHands;
            ComboIndex = comboIndex;
            HeavyComboIndex = heavyComboIndex;
            Is360 = is360;
            RangeOverride = rangeOverride;
            IsFinisher = isFinisher;
        }
    }

    /// <summary>
    /// Execution callbacks implemented by the PlayerEquipment MonoBehaviour adapter.
    /// </summary>
    public interface IEquipmentUseCallbacks
    {
        void ConsumeAttackStamina(float amount);
        bool ExecuteRangedUse(in EquipmentUseContext context);
        bool ExecuteMeleeUse(in EquipmentUseContext context);
        bool ExecuteSkillUse(in EquipmentUseContext context);
    }

    /// <summary>
    /// Role-based OCP strategy interface for handling equipment usage without concrete type checks in PlayerEquipment.
    /// </summary>
    public interface IEquipmentUseHandler
    {
        bool CanHandle(in EquippedWeaponDescriptor weapon, EquipmentAttackKind kind, bool allowBareHands);
        bool Execute(in EquipmentUseContext context, IEquipmentUseCallbacks callbacks);
    }

    public sealed class RangedWeaponUseHandler : IEquipmentUseHandler
    {
        public bool CanHandle(in EquippedWeaponDescriptor weapon, EquipmentAttackKind kind, bool allowBareHands)
        {
            return weapon.IsWeapon && weapon.IsRangedWeapon;
        }

        public bool Execute(in EquipmentUseContext context, IEquipmentUseCallbacks callbacks)
        {
            if (callbacks == null || !CanHandle(in context.Weapon, context.Kind, context.AllowBareHands))
            {
                return false;
            }

            if (context.StaminaCost > 0f)
            {
                callbacks.ConsumeAttackStamina(context.StaminaCost);
            }

            return callbacks.ExecuteRangedUse(in context);
        }
    }

    public sealed class MeleeWeaponUseHandler : IEquipmentUseHandler
    {
        public bool CanHandle(in EquippedWeaponDescriptor weapon, EquipmentAttackKind kind, bool allowBareHands)
        {
            return weapon.IsWeapon && !weapon.IsRangedWeapon;
        }

        public bool Execute(in EquipmentUseContext context, IEquipmentUseCallbacks callbacks)
        {
            if (callbacks == null || !CanHandle(in context.Weapon, context.Kind, context.AllowBareHands))
            {
                return false;
            }

            return context.Kind == EquipmentAttackKind.Skill
                ? callbacks.ExecuteSkillUse(in context)
                : callbacks.ExecuteMeleeUse(in context);
        }
    }

    public sealed class BareHandsUseHandler : IEquipmentUseHandler
    {
        public bool CanHandle(in EquippedWeaponDescriptor weapon, EquipmentAttackKind kind, bool allowBareHands)
        {
            return !weapon.IsWeapon && allowBareHands;
        }

        public bool Execute(in EquipmentUseContext context, IEquipmentUseCallbacks callbacks)
        {
            if (callbacks == null || !CanHandle(in context.Weapon, context.Kind, context.AllowBareHands))
            {
                return false;
            }

            return context.Kind == EquipmentAttackKind.Skill
                ? callbacks.ExecuteSkillUse(in context)
                : callbacks.ExecuteMeleeUse(in context);
        }
    }

    /// <summary>
    /// Pre-registered Zero-GC dispatcher selecting the matching IEquipmentUseHandler without per-frame allocation.
    /// </summary>
    public sealed class EquipmentUseDispatcher
    {
        private readonly IEquipmentUseHandler[] _handlers;

        public EquipmentUseDispatcher()
        {
            _handlers = new IEquipmentUseHandler[]
            {
                new RangedWeaponUseHandler(),
                new MeleeWeaponUseHandler(),
                new BareHandsUseHandler()
            };
        }

        public bool CanHandle(in EquippedWeaponDescriptor weapon, EquipmentAttackKind kind, bool allowBareHands)
        {
            for (int i = 0; i < _handlers.Length; i++)
            {
                if (_handlers[i].CanHandle(in weapon, kind, allowBareHands))
                {
                    return true;
                }
            }

            return false;
        }

        public bool TryDispatch(in EquipmentUseContext context, IEquipmentUseCallbacks callbacks)
        {
            if (callbacks == null) return false;

            for (int i = 0; i < _handlers.Length; i++)
            {
                IEquipmentUseHandler handler = _handlers[i];
                if (handler.CanHandle(in context.Weapon, context.Kind, context.AllowBareHands))
                {
                    return handler.Execute(in context, callbacks);
                }
            }

            return false;
        }
    }
}
