using System;
using Godot;

namespace Gravebound.Combat;

public static class CombatMath
{
    public const float MaxResistancePercent = 75.0f;

    public static float CalculateArmorMitigatedDamage(float rawDamage, float armor)
    {
        if (float.IsNaN(rawDamage) || rawDamage <= 0.0f)
        {
            return 0.0f;
        }

        float clampedArmor = float.IsNaN(armor) ? 0.0f : MathF.Max(0.0f, armor);
        return rawDamage * (100.0f / (100.0f + clampedArmor));
    }

    public static float CalculateResistanceMitigatedDamage(float rawDamage, float resistancePercent)
    {
        if (float.IsNaN(rawDamage) || rawDamage <= 0.0f)
        {
            return 0.0f;
        }

        float clampedRes = float.IsNaN(resistancePercent)
            ? 0.0f
            : Math.Clamp(resistancePercent, 0.0f, MaxResistancePercent);
        return rawDamage * (1.0f - (clampedRes / 100.0f));
    }

    public static float CalculateMitigatedDamage(
        float rawDamage,
        DamageType damageType,
        float armor,
        float fireResist = 0.0f,
        float coldResist = 0.0f,
        float poisonResist = 0.0f)
    {
        return damageType switch
        {
            DamageType.Fire => CalculateResistanceMitigatedDamage(rawDamage, fireResist),
            DamageType.Cold => CalculateResistanceMitigatedDamage(rawDamage, coldResist),
            DamageType.Poison => CalculateResistanceMitigatedDamage(rawDamage, poisonResist),
            _ => CalculateArmorMitigatedDamage(rawDamage, armor)
        };
    }

    public static bool IsWithinCleaveArc(
        Vector3 origin,
        Vector3 forward,
        Vector3 targetPosition,
        float range,
        float arcDegrees,
        float targetRadius = 0.0f)
    {
        if (range < 0.0f || arcDegrees <= 0.0f)
        {
            return false;
        }

        Vector3 toTarget = new Vector3(targetPosition.X - origin.X, 0.0f, targetPosition.Z - origin.Z);
        float dist = toTarget.Length();
        float effectiveRange = range + MathF.Max(0.0f, targetRadius);

        if (dist > effectiveRange)
        {
            return false;
        }

        // Target is directly overlapping the caster
        if (dist <= 0.001f)
        {
            return true;
        }

        if (arcDegrees >= 360.0f)
        {
            return true;
        }

        Vector3 flatForward = new Vector3(forward.X, 0.0f, forward.Z);
        if (flatForward.LengthSquared() <= 0.000001f)
        {
            return true;
        }

        flatForward = flatForward.Normalized();
        float dot = Math.Clamp(flatForward.Dot(toTarget / dist), -1.0f, 1.0f);
        float angleDeg = MathF.Acos(dot) * (180.0f / MathF.PI);
        return angleDeg <= (arcDegrees * 0.5f) + 0.001f;
    }

    public static float ComputeZoomFactor(float distance, float minZoom, float maxZoom)
    {
        float range = maxZoom - minZoom;
        if (range <= 0.0001f)
        {
            return 0.0f;
        }

        return Math.Clamp((distance - minZoom) / range, 0.0f, 1.0f);
    }
}
