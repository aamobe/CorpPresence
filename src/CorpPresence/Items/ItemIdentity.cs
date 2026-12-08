using System;
using System.Collections.Generic;

namespace CorpPresence;

internal static class ItemIdentity
{
	internal sealed record Entry(string Id, string LegacyId, string LegacySprite, string Goods, string Company);

	public static IReadOnlyList<Entry> All { get; } = Array.AsReadOnly(new Entry[]
	{
		Good("stamina", "pink_alt_injector"),
		Good("painblock", "pink_alt_injector"),
		Good("gloves", "toothpaste"),
		Good("patch", "toothpaste"),
		Good("sign", "toothpaste"),
		Good("elixir", "skincare_cream"),
		Good("mask", "skincare_cream"),
		Good("candle", "skincare_cream"),
		Good("rosen_revolver", "revolver"),
		Good("rosen_rifle", "shotgun"),
		Good("zhuoyue_battery", "energy_credit"),
		Good("mutual_medkit", "common_medical"),
		Good("freedom_walkman", "skincare_cream"),
		Good("anchor_cell", "energy_credit"),
		Good("meridian_cert", "cert1"),
		Good("leviathan", "portable_water_purifier"),
		Good("crate_pastel", "ammo_box"),
		Good("crate_davre", "ammo_box"),
		Good("crate_solana", "ammo_box"),
		Good("crate_carmicheal", "ammo_box"),
		Good("crate_meridian", "ammo_box"),
		Good("crate_spacer", "ammo_box"),
		Good("crate_jackson_private", "ammo_box"),
		Good(PowderSieve.Key, null),
		Good(SinteringStation.Key, null),
		Good(CraftingStation.Key, null),
		Good(CraftingStation.SiliconPlate, null),
		Good(CraftingStation.Substrate, null),
		Good(CraftingStation.Blueprint, null),
		Good(MineralCrusher.Key, null),
		Good("cen_feeder", null),
		Good(IndustrialPump.Key, null),
		Good(CoreCalibration.Key, null),
		Good(FoldedFactory.Key, null),
		Good(PhaseRecoveryStation.Key, null),
		Good(PhaseRecoveryStation.Winch, null),
		Good(PhaseRecoveryStation.Drive, null),
		Good(JointWaterWork.Kit, null),
		Good(MeridianCoreIntake.TimingFeed, null),
		Good(MeridianCoreIntake.PhaseFeed, null),
		Good(MeridianCoreIntake.TimingCore, null),
		Good(MeridianCoreIntake.PhaseCore, null),
		Good(MineralGrowthStation.Key, null),
		Good(MineralGrowthBatch.OreBlueprint, null),
		Good(MineralGrowthBatch.LightSaltBlueprint, null),
		Good(PowderBox.Key, null),
		Good("salvage_electronics", null),
		Good("spent_lining", null),
		Good("hearth_tile", null),
		Good("powder_classifier", null),
		Good("coarse_silica_grit", null),
		Good("fine_silica_grit", null),
		Good("fine_screen", null),
		Good("crystal_sleeve", null),
		Good("light_salt_grit", null),
		Good("wear_alloy_blank", null),
		Good("standard_alloy_rod", null),
		Good("wear_alloy_rod", null),
		Good("conductive_alloy_rod", null),
		Good("trial_alloy_rod", null),
		Good(RodMaterial.CladRod, null),
		Good("short_alloy_rod", null),
		Good("rolled_alloy_strip", null),
		Good("drawn_wire_blank", null),
		Good("porous_sleeve_blank", null),
		Good("alloy_offcut", null),
		Good("feed_shaft", null),
		Good("feed_sleeve", null),
		Good("industrial_coil", null),
		Good("axial_lead", null),
		Good("sieve_return_guide", null),
		Good("pump_filter_basket", null),
		Good(RodMaterial.PressureShell, null),
		Good(RodMaterial.WetContact, null),
		Good(RodMaterial.ToothRoller, null),
		Good(RodMaterial.CastingDie, null),
		Good(RodMaterial.ClassifierSupport, null),
		Good(RodMaterial.GrowthGuide, null),
		Good("mechanical_lubricant", null),
		Good("wear_alloy_powder", null),
		Good("conductive_blend", null),
		Good("pump_contact", null),
		Good("filter_blank", null),
		Good("filter_liner", null),
		Good("pump_frame", null),
		Good("filter_unit", null),
		Good("rosen_spent_contact", null),
		Good("heavy_screen_pad", null),
		Good("returned_filter_shell", null),
		Good("cleaned_filter_shell", null),
		Good(AlcoholPreparationStation.Key, null),
		Good("cartel_reactor", null),
		Good("blue_shell_resin", null),
		Good("light_salt_core", null),
		Good("sleep_moss_gel", null),
		Good("light_salt_precipitate", null),
		Good("zol_tablets", null),
		Good("nicotine_tin", null),
		Good("ice_shard_pouch", null),
		Good("sleep_moss_seed", null), Good("sleep_moss_block", null),
		Good("tobacco_seed", "kotton_seed"),
		Good("oilflower_seed", "ammo_box"),
		Good("oilflower", "ammo_box"),
		Good(Perfume.OilKey, "ammo_box"),
		Good(Perfume.LegacyOilBottleKey, "ammo_box"),
		Good(Perfume.RedKey, "ammo_box"),
		Good(Perfume.BlueKey, "ammo_box"),
		Good(Perfume.ExtractorKey, "ammo_box"),
		Good(Perfume.BloodKey, "ammo_box"),
		Good(Perfume.MixerKey, "ammo_box"),
		Good(Perfume.CollectorKey, "ammo_box"),
		Good("tobacco_leaf", "ammo_box"),
		Good("loose_cigarette", "ammo_box"),
		Good("rolling_machine", "ammo_box"),
		Good("packaging_machine", "ammo_box"),
		Good("hemingway_stamp", "ammo_box"),
		Good("fine_mince", "ammo_box"),
		Good("coarse_mince", "ammo_box"),
		Good("fruit_paste", "ammo_box"),
		Good("fresh_meat_can", "ammo_box"),
		Good("meat_grinder", "ammo_box"),
		Good("canning_machine", "ammo_box"),
		Good("fish_mince", "ammo_box"),
		Good("crab_stick", "ammo_box"),
		Good("fish_can", "ammo_box"),
		Good("seafood_sealer", "ammo_box"),
		Good(RatWheelGenerator.GoodsKey, "ammo_box"),
		new Entry(MachineAutomation.ItemId, null, "corp_med_" + MachineAutomation.Key, MachineAutomation.Key, null),
		new Entry(ProductionWorkBay.ItemId, null, ProductionWorkBay.SpriteKey, ProductionWorkBay.GoodsKey, null),
		new Entry(CargoWarehouse.ItemId, null, CargoWarehouse.SpriteKey, CargoWarehouse.GoodsKey, null),
		new Entry(CargoWarehouse.MangoId, null, "corp_med_" + CargoWarehouse.MangoKey, CargoWarehouse.MangoKey, null),
		new Entry("corp_presence_mango_backpack", null, "corp_med_mango_backpack", "mango_backpack", null),
		new Entry(UfoBackpack.ItemId, null, "corp_med_ufo_backpack", UfoBackpack.Key, null),
        new Entry(FufuDoll.ItemId, null, "corp_med_fufu_doll", FufuDoll.Key, null),
		new Entry(WasteBattery.ItemId, null, "corp_med_waste_battery", WasteBattery.Key, null),
		new Entry(CargoWarehouse.ModuleId, null, CargoWarehouse.ModuleSpriteKey, CargoWarehouse.ModuleKey, null),
		new Entry(CargoWarehouse.ControllerId, null, CargoWarehouse.ControllerSpriteKey, CargoWarehouse.ControllerKey, null),
		Good("forged_billet", "ammo_box"),
		Good("custom_dagger", "ammo_box"),
		Good("custom_saber", "ammo_box"),
		Good("custom_machete", "ammo_box"),
		Good("forge_furnace", "ammo_box"),
		Good("forge_anvil", "ammo_box"),
#if LOWER_FOUNDRY_PREVIEW
		Good(RodMaterial.UtilityKnife, null),
		Good(RodMaterial.CuttingInsert, null),
#endif
		Good("silverblood", "ammo_box"),
		Good("blood_drawer", "ammo_box"),
		Good("silver_blood", "ammo_box"),
		Good("isomer_vial", "ammo_box"),
		Good("carapace_small", "ammo_box"),
		Good("carapace_medium", "ammo_box"),
		Good("carapace_full", "ammo_box"),
		Good("rejuvenation", "ammo_box"),
		Good("implant_compat", "ammo_box"),
		Good("isomer_gel", "ammo_box"),
		Good("isomer_reactor", "ammo_box"),
		Good("anon_parcel", "ammo_box"),
		Good("sb_handbook", "ammo_box"),
		Good("friend_medal", "cert1"),
		Good("agent_cert", "cert4"),
		Good("rebel_token", "cert1"),
		Good("lower_rep_cert", "cert2"),
		Good("fate_coin_pastel", "gamblers_coin"),
		Good("fate_coin_solana", "gamblers_coin"),
		Good("fate_coin_carmicheal", "gamblers_coin"),
		Good("fate_coin_meridian", "gamblers_coin"),
		Good("fate_coin_davre", "gamblers_coin"),
		new Entry("corp_presence_candle_lit", "skincare_cream", "corp_med_candle_lit", "candle", null),
		new Entry("corp_presence_card_pastel", "card_pharma", "corp_card_pastel", null, "pastel"),
		new Entry("corp_presence_card_solana", "card_pharma", "corp_card_solana", null, "solana"),
		new Entry("corp_presence_card_carmicheal", "card_pharma", "corp_card_carmicheal", null, "carmicheal"),
		new Entry("corp_presence_card_meridian", "card_pharma", "corp_card_meridian", null, "meridian"),
		new Entry("corp_presence_card_davre", "card_pharma", "corp_card_davre", null, "davre")
	});

	// Preserve the original IL order: the table must exist before indexing it.
	private static readonly Dictionary<string, Entry> ById = BuildIndex();

	private static Entry Good(string key, string legacy)
	{
		return new Entry("corp_presence_" + key, legacy, "corp_med_" + key, key, null);
	}

	private static Dictionary<string, Entry> BuildIndex()
	{
		Dictionary<string, Entry> dictionary = new Dictionary<string, Entry>(StringComparer.Ordinal);
		foreach (Entry item in All)
		{
			dictionary.Add(item.Id, item);
		}
		return dictionary;
	}

	public static Entry Find(string identifier, string spritePath)
	{
		if (identifier == null)
		{
			return null;
		}
		if (ById.TryGetValue(identifier, out var value))
		{
			return value;
		}
		if (spritePath == null)
		{
			return null;
		}
		return ByLegacy.TryGetValue((identifier, spritePath), out value) ? value : null;
	}

	// 旧版物品按（旧编号, 旧贴图）查表；原版物品每次存档都会查一次，不再逐条比对
	private static readonly Dictionary<(string, string), Entry> ByLegacy = BuildLegacyIndex();

	private static Dictionary<(string, string), Entry> BuildLegacyIndex()
	{
		var dictionary = new Dictionary<(string, string), Entry>();
		foreach (Entry item in All)
		{
			// 和原来的逐条比对一样，同一组旧编号和贴图以表里第一条为准
			if (item.LegacyId != null && item.LegacySprite != null && !dictionary.ContainsKey((item.LegacyId, item.LegacySprite)))
			{
				dictionary.Add((item.LegacyId, item.LegacySprite), item);
			}
		}
		return dictionary;
	}

	public static string ResolveId(string identifier, string spritePath)
	{
		return Find(identifier, spritePath)?.Id;
	}

	public static string GoodsKey(string identifier, string spritePath)
	{
		return Find(identifier, spritePath)?.Goods;
	}

	public static string CardKey(string identifier, string spritePath)
	{
		return Find(identifier, spritePath)?.Company;
	}

	public static Entry ForGoods(string key)
	{
		if (key != null)
		{
			return Find("corp_presence_" + key, null);
		}
		return null;
	}

	public static Entry ForCard(string company)
	{
		if (company != null)
		{
			return Find("corp_presence_card_" + company, null);
		}
		return null;
	}
}
