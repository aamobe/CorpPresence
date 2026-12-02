using System;
using System.Collections.Generic;
using CorpPresence.UI;

namespace CorpPresence;

internal static class Phone
{
	private const int Regular = 4;

	private const int NotResponding = 1;

	private const int Supplier = 1;

	private static readonly HashSet<long> Warned = new HashSet<long>();
	private static long _callGeneration;

	public const string Shunned = "LLAVOIDED";

	public static void Register(Dictionary<long, StorePhoneClient> dict)
	{
		if (dict == null || Settings.CleanupForUninstall)
		{
			return;
		}
		Company[] all = Companies.All;
		MangoGift.Register(dict);
		WasteBatteryGift.Register(dict);
		UfoBackpackGift.Register(dict);
		FufuDollGift.Register(dict);
		foreach (Company company in all)
		{
			if (dict.ContainsKey(company.PhoneNumber))
			{
				StorePhoneClient storePhoneClient = dict[company.PhoneNumber];
				if (Owns(storePhoneClient, company))
				{
					Sync(company, storePhoneClient);
				}
				else
				{
					WarnTaken(company, storePhoneClient);
				}
				continue;
			}
			StorePhoneClient storePhoneClient2 = new StorePhoneClient
			{
				phoneClientType = StorePhoneClient.PhoneClientType.Supplier,
				displayName = company.Name,
				locID = LocId(company),
				dialogFuncId = "",
				cooldownDuration = 0,
				currentCooldown = 0
			};
			Sync(company, storePhoneClient2);
			dict.Add(company.PhoneNumber, storePhoneClient2);
		}
	}

	public static string LocId(Company c)
	{
		return "corp_phone_" + c.Id;
	}

	public static bool Owns(StorePhoneClient client, Company c)
	{
		if (client != null)
		{
			return client.locID == LocId(c);
		}
		return false;
	}

	private static void WarnTaken(Company c, StorePhoneClient other)
	{
		if (Warned.Add(c.PhoneNumber))
		{
			ModLog.Warn(string.Format("号码 {0} 已被别的模组占用（{1}），{2}的电话不登记，以免改动对方的电话", c.PhoneNumber, other?.displayName ?? other?.locID ?? "未知", c.Name));
		}
	}

	public static bool IsOurs(long number, Company c)
	{
		Dictionary<long, StorePhoneClient> dictionary = SaveSlot.CurrentStore?.PhoneClientDict;
		if (dictionary != null && dictionary.ContainsKey(number))
		{
			return Owns(dictionary[number], c);
		}
		return true;
	}

	public static bool Available(Company c) =>
		c.Active && (c is JacksonContact or WorkshopContact || (Companies.StateOf(c)?.CardGiven ?? false)
			|| c is MeridianCo && MeridianIndustrial.Referred(CorpState.Get()));

	private static void Sync(Company c, StorePhoneClient client)
	{
		bool flag = Available(c);
		client.phoneState = ((!flag) ? StorePhoneClient.PhoneState.NotResponding : StorePhoneClient.PhoneState.Regular);
		client.dialedBefore = flag;
	}

	public static void Activate(Company c)
	{
		try
		{
			Dictionary<long, StorePhoneClient> dictionary = SaveSlot.CurrentStore?.PhoneClientDict;
			if (dictionary != null)
			{
				if (!dictionary.ContainsKey(c.PhoneNumber))
				{
					Register(dictionary);
				}
				else if (Owns(dictionary[c.PhoneNumber], c))
				{
					Sync(c, dictionary[c.PhoneNumber]);
				}
				else
				{
					WarnTaken(c, dictionary[c.PhoneNumber]);
				}
			}
		}
		catch (Exception ex)
		{
			ModLog.Warn("电话登记失败：" + ex.Message);
		}
	}

	public static void WarnIfShunned(long number)
	{
		Company company = Companies.ByNumber(number);
		if (company != null)
		{
			CompanyState companyState = Companies.StateOf(company);
			if (companyState != null && companyState.CardGiven && StoreReputation.IsPerkUnlocked("LLAVOIDED"))
			{
				StoreUIManager.Instance?.Notify(L.K("composed.phone.warnIfShunned.wonTTakeYourCallYouRe", company.Name + "拒接了你的电话：你在下层区“狗嫌人厌”，供货商都不愿和你来往。", System.Runtime.CompilerServices.FormattableStringFactory.Create("{0} won\u0027t take your call: you\u0027re a pariah in the Lower Levels, and no supplier wants to deal with you.", new object[] { company.Name })));
			}
		}
	}

	public static int RemoveAll()
	{
		Dictionary<long, StorePhoneClient> dictionary = SaveSlot.CurrentStore?.PhoneClientDict;
		if (dictionary == null)
		{
			return 0;
		}
		int num = 0;
		if (dictionary.TryGetValue(MangoGift.Number, out var mango) && mango.locID == MangoGift.PhoneId && dictionary.Remove(MangoGift.Number)) num++;
		if (dictionary.TryGetValue(WasteBatteryGift.Number, out var waste) && waste.locID == WasteBatteryGift.PhoneId && dictionary.Remove(WasteBatteryGift.Number)) num++;
		if (dictionary.TryGetValue(UfoBackpackGift.Number, out var ufo) && ufo.locID == UfoBackpackGift.PhoneId && dictionary.Remove(UfoBackpackGift.Number)) num++;
		if (dictionary.TryGetValue(FufuDollGift.Number, out var fufu) && fufu.locID == FufuDollGift.PhoneId && dictionary.Remove(FufuDollGift.Number)) num++;
		Company[] all = Companies.All;
		foreach (Company company in all)
		{
			if (dictionary.ContainsKey(company.PhoneNumber) && Owns(dictionary[company.PhoneNumber], company) && dictionary.Remove(company.PhoneNumber))
			{
				num++;
			}
		}
		return num;
	}

	public static void RegisterCurrent()
	{
		try
		{
			Register(SaveSlot.CurrentStore?.PhoneClientDict);
		}
		catch (Exception ex)
		{
			ModLog.Warn("电话登记失败：" + ex.Message);
		}
	}

	public static Dialogue CallDialog(Company c)
	{
		long generation = unchecked(++_callGeneration);
		Dialogue dialogue = !Malice.Malice.IsInstalled ? null : Ext.Ask("CallDialog", () => Malice.Envoy.MentorCall(c), null);
		if (dialogue != null)
		{
			return dialogue;
		}
		StoreSession session = StoreSession.Capture();
		bool SessionCurrent() => generation == _callGeneration && session.IsCurrent;
		bool CallCurrent() => SessionCurrent() && Owns(PhoneUIManager.Instance?.currentPhoneClient, c);
		bool opened = false;
		bool hungUp = false;
		string deskName = c.DeskName;
		string[] frontDesk = c.FrontDesk;
		string text = frontDesk[new Random().Next(frontDesk.Length)];
		string text2 = (string.IsNullOrEmpty(c.DeskAsk) ? text : (text + "\n" + c.DeskAsk));
		if (c is MeridianCo && MeridianIndustrial.Referred(CorpState.Get()) && Companies.StateOf(c)?.CardGiven != true)
		{
			deskName = L.T("罗森 · 子午线工坊", "Rosen · Meridian workshop");
			text2 = L.T("阿岑把借机记录给我了。把试制的给料轴带到规格单，我来验收。",
				"Cen sent me your feeder trial record. Bring a feed shaft to the service desk for inspection.");
		}
		Dialogue dialogue2 = new Dialogue().SetText(deskName, text2);
		string browse = c is JacksonContact ? L.K("presentation.phone.callDialog.machinesParts", "看看机器和配件", "Machines and parts") : L.K("presentation.phone.callDialog.browseServices", "浏览服务", "Browse services");
		Dialogue dialogue3 = new Dialogue().SetText("PLAYER", browse);
		Dialogue dialogue4 = new Dialogue().SetText("PLAYER", L.K("presentation.phone.callDialog.hangUp", "挂断", "Hang up"));
		dialogue3.NextDialogue().SetText(deskName, c is JacksonContact ? L.K("presentation.phone.callDialog.hereSListSeeIf", "目录发给你了，看看有没有用得上的。", "Here's the list. See if anything looks useful.") : L.K("presentation.phone.callDialog.courseOpeningOurServiceCatalog", "好的，这就为您打开服务目录。", "Of course. Opening our service catalog now.")).SetStartAction(() =>
		{
			if (opened || !CallCurrent()) return;
			opened = true;
			try
			{
				CompanyWindow.Open(c);
			}
			catch (Exception arg)
			{
				try { ModLog.Warn($"打开面板失败：{arg}"); } catch { }
			}
			if (!CallCurrent()) return;
			try
			{
				PhoneUIManager.Instance?.CloseUI();
			}
			catch
			{
			}
			if (!SessionCurrent()) return;
			try
			{
				PhoneUIManager.Instance?.OnPhoneDialogEnd(playEndSound: false);
			}
			catch
			{
			}
		});
		dialogue4.NextDialogue().SetText(deskName, c is JacksonContact ? L.K("presentation.phone.callDialog.allRightCallMeIf", "行，有需要再打来。", "All right. Call me if you need anything.") : L.K("presentation.phone.callDialog.thankCallingGoodbye", "感谢来电，再见。", "Thank you for calling. Goodbye.")).SetEndAction(() =>
		{
			if (hungUp || !CallCurrent()) return;
			hungUp = true;
			try
			{
				PhoneUIManager.Instance?.OnPhoneDialogEnd();
			}
			catch
			{
			}
		});
		dialogue2.AddChoice(Compat.ChoiceIcon(), browse, "", dialogue3);
		dialogue2.AddChoice(Compat.ChoiceIcon(), L.K("presentation.phone.callDialog.hangUp", "挂断", "Hang up"), "", dialogue4);
		return dialogue2;
	}

	public static Action GuardCall(Company c, Action action)
	{
		StoreSession session = StoreSession.Capture();
		long generation = _callGeneration;
		bool done = false;
		return () =>
		{
			if (done || generation != _callGeneration || !session.IsCurrent || !Owns(PhoneUIManager.Instance?.currentPhoneClient, c)) return;
			done = true;
			action();
		};
	}
}
