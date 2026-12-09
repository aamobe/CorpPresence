using System;
using System.Collections.Generic;
using System.Linq;
namespace CorpPresence;
internal static partial class IndustrialRetirement
{
    internal static readonly HashSet<string> Keys = new(StringComparer.Ordinal)
    {
        "powder_sieve",
        "sintering_station",
        "crafting_station",
        "silicon_plate",
        "electronic_substrate",
        "electronic_blueprint",
        "mineral_crusher",
        "cen_feeder",
        "industrial_pump",
        "core_calibration_bench",
        "folded_factory",
        "phase_recovery_station",
        "phase_heavy_winch",
        "phase_conductor",
        "water_service_kit",
        "spent_timing_controller",
        "retired_phase_locator",
        "verified_timing_core",
        "verified_phase_core",
        "mineral_growth_station",
        "mineral_ore_blueprint",
        "light_salt_blueprint",
        "powder_box",
        "salvage_electronics",
        "spent_lining",
        "hearth_tile",
        "powder_classifier",
        "coarse_silica_grit",
        "fine_silica_grit",
        "fine_screen",
        "crystal_sleeve",
        "light_salt_grit",
        "wear_alloy_blank",
        "standard_alloy_rod",
        "wear_alloy_rod",
        "conductive_alloy_rod",
        "trial_alloy_rod",
        "clad_alloy_rod",
        "short_alloy_rod",
        "rolled_alloy_strip",
        "drawn_wire_blank",
        "porous_sleeve_blank",
        "alloy_offcut",
        "feed_shaft",
        "feed_sleeve",
        "industrial_coil",
        "axial_lead",
        "sieve_return_guide",
        "pump_filter_basket",
        "pump_pressure_shell",
        "wet_pump_contact",
        "crusher_tooth_roller",
        "dense_trial_die",
        "classifier_support",
        "mineral_growth_guide",
        "mechanical_lubricant",
        "wear_alloy_powder",
        "conductive_blend",
        "pump_contact",
        "filter_blank",
        "filter_liner",
        "pump_frame",
        "filter_unit",
        "rosen_spent_contact",
        "heavy_screen_pad",
        "returned_filter_shell",
        "cleaned_filter_shell",
        "alcohol_preparation_station",
        "cartel_reactor",
        "blue_shell_resin",
        "light_salt_core",
        "sleep_moss_gel",
        "light_salt_precipitate",
        "zol_tablets",
        "nicotine_tin",
        "ice_shard_pouch",
        "sleep_moss_seed",
        "sleep_moss_block",
        "workshop_utility_knife",
        "workshop_cutting_insert",
    };
    internal static bool Retired(string id) => id != null && (id.StartsWith("corp_presence_", StringComparison.Ordinal)
        ? Keys.Contains(id.Substring("corp_presence_".Length)) : id.StartsWith("@", StringComparison.Ordinal) && Keys.Contains(id.Substring(1)));

    internal static bool LegacyLayout(string json)
    {
        var workshop = Newtonsoft.Json.Linq.JObject.Parse(json)["Workshop"];
        return workshop is Newtonsoft.Json.Linq.JObject && ((string)workshop["CenKit"] is null or "foundry_preview");
    }

    internal static void CleanState(CorpState root)
    {
        root.Characters?.Remove("lower_machinist");
        root.Characters?.Remove("cartel_shizuka");
        root.Companies?.Remove("lower_mutual");
        root.Companies?.Remove("cartel_supplies");
        if (root.Companies == null) return;
        foreach (var company in root.Companies.Values)
        {
            if (company?.Orders == null) continue;
            foreach (var order in company.Orders.ToArray())
            {
                if (order?.Items == null) continue;
                int removed = order.Items.RemoveAll(Retired);
                if (removed > 0 && order.Cash == 0 && order.Items.Count == 0) company.Orders.Remove(order);
            }
        }
    }

}
