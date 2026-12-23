using System;
using System.Collections.Generic;
using System.Reflection;
using CorpPresence.Runtime;
using CorpPresence.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CorpPresence;

internal static partial class Hooks
{
	private static bool BeforeSave(PlayerStore __instance)
	{
		if (!ReferenceEquals(SaveSlot.CurrentStore, __instance)) return true;
		if (CompanyTransaction.DeferSave(__instance, () => Guard("工坊结算后保存", __instance.SaveGame), DaytimeSave.Capture)) return false;
		// A recursive write here would serialize a half-prepared snapshot before the outer write.
		if (!SavePreparation.TryEnter()) return false;
		try
		{
			Guard("工业线移除", IndustrialRetirement.CleanupLoaded);
			Guard("写入存档", CorpState.Save);
			Ext.BeforeSave.Publish();
			Guard("卸载前清理", Cleanup.BeforeSave);
		}
		catch (Exception error)
		{
			try { ModLog.Warn("公司保存准备失败，继续原版保存：" + error.Message); } catch { }
		}
		finally { SavePreparation.Exit(); }
		return true;
	}

	// Timer and manual saves both scope IsAutosaving to AutoSave(). Older builds lack both APIs.
	private static class DaytimeSave
	{
		private static readonly MethodInfo Active = AccessTools.Method(typeof(PlayerStore), "get_IsAutosaving", Type.EmptyTypes);
		private static readonly MethodInfo Save = AccessTools.Method(typeof(PlayerStore), "AutoSave", Type.EmptyTypes);

		internal static Action Capture(PlayerStore store)
		{
			if (Active == null || Save == null) return null;
			bool daytime = false;
			Guard("读取原版日内保存标记", () => daytime = Active.Invoke(store, null) is true);
			if (!daytime) return null;
			return () => Guard("结算后日内保存", () => Save.Invoke(store, null));
		}
	}

	private static void BeforeStoreTransition()
	{
		CorpState.EndNewRun();
		StoreSession.Invalidate();
		CargoSortWindow.Close();
		CargoWarehouse.ResetControllerStock();
		_pendingVendingWater = 0;
		LoadedItemRepair.Reset();
		Guard("换档配送清理", Crates.Reset);
		Guard("换档估价清理", CatalogPricing.Reset);
	}

	internal static void InstallStoreScene() => SceneManager.activeSceneChanged += OnStoreSceneChanged;

	internal static void UninstallStoreScene() => SceneManager.activeSceneChanged -= OnStoreSceneChanged;

	private static void OnStoreSceneChanged(Scene previous, Scene next)
	{
		if (next.name == "EmporiumMenu")
		{
			ClearLoadState();
			Guard("返回主菜单清理公司会话", ResetState);
		}
	}

	private static void AfterStartNewGame(bool __runOriginal)
	{
		if (!__runOriginal) return;
		ClearLoadState();
		ResetState();
		CorpState.BeginNewRun();
	}

	private static void ResetState()
	{
		BeforeStoreTransition();
		CorpState.Current = null;
		Services.ResetNightly();
		Engine.BuyActive = false;
		try { CompanyWindow.Close(); }
		catch (Exception error)
		{
			try { ModLog.Warn("换档关闭面板失败，继续重置公司状态：" + error.Message); } catch { }
		}
		try { Ext.StateReset.Publish(); }
		catch (Exception error)
		{
			try { ModLog.Warn("重置扩展状态失败：" + error.Message); } catch { }
		}
	}
}
