using System;

namespace CorpPresence;

// Money is integral. Round once, after quality and batch size are known.
internal static class ProductRates
{
    internal const int Basic = 40, Finished = 65, Precision = 100;

    internal static long Price(long original, int increase)
    {
        if (original <= 0 || increase == 0) return original;
        decimal ceiling = Math.Min((decimal)original * 2, long.MaxValue);
        decimal adjusted = (decimal)original * (100 + increase) / 100;
        if (ceiling < 10) return (long)Math.Min(ceiling, Math.Ceiling(adjusted));
        return (long)Math.Min(10 * Math.Floor(ceiling / 10), 10 * Math.Ceiling(adjusted / 10));
    }

    internal static int Premium(int original, int increase, int ordinaryPrice)
    {
        long capped = 2L * original / 10 * 10;
        return (int)Math.Min(capped, Math.Max(Price(original, increase), ordinaryPrice + 10L));
    }

    internal static int Tier(string id) => id != null && !id.StartsWith("corp_presence_", StringComparison.Ordinal)
        ? 0 : id switch
    {
        "corp_presence_loose_cigarette" or "corp_presence_fine_mince" or "corp_presence_coarse_mince"
        or "corp_presence_fish_mince" or "corp_presence_fruit_paste" or "corp_presence_alloy_offcut"
        or "corp_presence_coarse_silica_grit" or "corp_presence_fine_silica_grit" => Basic,
        "corp_presence_workshop_cutting_insert" or "corp_presence_verified_timing_core" or "corp_presence_verified_phase_core"
        or "corp_presence_industrial_pump" or "corp_presence_core_calibration_bench" or "corp_presence_folded_factory"
        or "corp_presence_phase_recovery_station" or "corp_presence_dense_trial_die" or "corp_presence_classifier_support"
        or "corp_presence_crusher_tooth_roller" => Precision,
        _ => Finished
    };
}
