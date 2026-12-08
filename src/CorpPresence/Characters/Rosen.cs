using System;
using System.Collections.Generic;
using System.Linq;

namespace CorpPresence;

internal sealed class Rosen : Character
{
	private const string Sentinel = "@glock_receiver";

	private const string Peacemaker = "@smg";

	private const string Bulwark = "@shotgun";

	private const string Ammo = "heavy_pistol_ammo";

	private const string AmmoAP = "heavy_pistol_ammo_p";

	private const string AmmoNL = "heavy_pistol_ammo_nl";

	public const string Revolver = "@rosen_revolver";

	public const string Rifle = "@rosen_rifle";

	public static string SaleBlocked(string id)
	{
		// Match GunsItemDirectory, including the base revolver and shotgun used by the handmade models.
		var (type, level) = id switch
		{
			Ammo => ("AMMUNITION", 1),
			AmmoAP => ("AMMUNITION", 2),
			Sentinel or Revolver => ("FIREARM", 2),
			Peacemaker or Bulwark or Rifle => ("FIREARM", 3),
			_ => (null, 0)
		};
		if (level == 0 || (PlayerStore.Instance?.ActivePermits != null && PermitHelper.HavePermit(type, level)))
			return null;
		return id switch
		{
			Ammo => L.K("characters.rosen.saleBlocked.standardLiveRoundsRequireClass", "普通实弹需要一级售卖许可。", "Standard live rounds require a Class I ammunition sales permit."),
			AmmoAP => L.K("characters.rosen.saleBlocked.armorPiercingRoundsRequireClass", "穿甲弹需要二级售卖许可。", "Armor-piercing rounds require a Class II ammunition sales permit."),
			Sentinel or Revolver => L.K("characters.rosen.saleBlocked.requiresClassIIFirearmSales", "需要二级枪械售卖许可。", "Requires a Class II firearm sales permit."),
			_ => L.K("characters.rosen.saleBlocked.requiresClassIIIFirearmSales", "需要三级枪械售卖许可。", "Requires a Class III firearm sales permit.")
		};
	}

	public override string Id => "rosen";

	public override string Name => L.K("characters.rosen.name.rosen", "罗森", "Rosen");

	public override string Faction => "FACTION_SECURITY";

	public override int[] Thresholds => new int[5] { 20, 40, 60, 80, 80 };

	public override int CashNeeded => 1000;

	public override string PortraitRef => "maleSecOff_0";

	public override string[] RefuseIds => new string[3] { "heavy_pistol_ammo", "heavy_pistol_ammo_p", "heavy_pistol_ammo_nl" };

	public override (int Min, int Max) DefaultDailyGap => (Min: 5, Max: 5);

	public override int BuyGoodsNeeded => 1;

	private static string Bye => L.K("characters.rosen.bye.takeCare", "保重。", "Take care.");
	private static string AmmoTerms => L.K("characters.rosen.ammoTerms.rubberRoundsAreOverCounter", "橡胶弹不用证。普通实弹看一级，穿甲弹看二级。", "Rubber rounds are over the counter. Live rounds need Class I. Armor-piercing needs Class II.");

	private static int Disc
	{
		get
		{
			if (!Settings.VanillaServices)
			{
				return 30;
			}
			return 20;
		}
	}

	private static string[] Talk => new string[6]
	{
		L.K("characters.rosen.talk.sentinelMkIIIDoesnT", "哨兵3型不会卡壳。至少宣传上是这样。", "The Sentinel Mk. III doesn't jam. At least, that's what the ads say."),
		L.K("characters.rosen.talk.nobodyUsesMoreThoseRubber", "就属治安部用那些橡胶头的软弹最多。报告上写着好看一点。", "Nobody uses more of those rubber-tipped rounds than Security. Looks a little better on the reports."),
		L.K("characters.rosen.talk.aPRoundsCostMoreBuy", "穿甲弹贵一点。真用得上再买。", "AP rounds cost more. Buy them if you need them."),
		DialogueText.Prefix(L.K("characters.rosen.talk.backFactoryOnceYearMaintenance", "每年都得回厂保养一次。", "Back to the factory once a year for maintenance."), "dialogue.actions.characters.rosen.talk.tapsHisRightArm", "敲了敲右臂", "taps his right arm"),
		L.K("characters.rosen.talk.thisScarDrillWhoKnew", "这道疤？演习。谁知道演习上的是实弹。", "This scar? A drill. Who knew they were using live rounds?"),
		L.K("characters.rosen.talk.meridianNeverSellsBlackMarket", "子午线可从来不卖给黑市，我们的活计只是损耗大了一点。", "Meridian never sells to the Black Market. We just lose a little more stock on the job.")
	};

	public override bool IsSide(int chapter)
	{
		return chapter == 5;
	}

	public override bool SideAllowed(int chapter, System.Action<bool, string> show = null)
	{
		if (chapter == 5)
		{
			return MeridianCo.Coop() >= 60;
		}
		return true;
	}

	public override int CashFor(int chapter)
	{
		if (chapter != 5)
		{
			return CashNeeded;
		}
		return MeridianCo.ForgeFee;
	}

	public override string Portrait(CharacterState s, string kind)
	{
		return "meridian_rosen";
	}

	public override bool DailyBuyer(CharacterState s)
	{
		return true;
	}

	public override bool DailyAccepts(GameItem item)
	{
		return Character.HasTag(item, "MATERIAL");
	}

	public override string[] WantTags(bool daily)
	{
		if (!daily)
		{
			return Array.Empty<string>();
		}
		return new string[1] { "MATERIAL" };
	}

	public override GameItem MakeItem(string id)
	{
		if (SaleBlocked(id) != null) return null;
		bool flag;
		switch (id)
		{
		case "@glock_receiver":
		case "@smg":
		case "@shotgun":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return MeridianCo.MakeNew(id);
		}
		if (id == "@forge_set")
		{
			return Crates.MakeFilled("crate_meridian", "forge_furnace", "forge_anvil", "forged_billet", "forged_billet", "forged_billet");
		}
		return base.MakeItem(id);
	}

	public override bool IsBuyChapter(int chapter)
	{
		return false;
	}

	public override int BuyGoodsHeld()
	{
		return 0;
	}

	public override bool Accepts(GameItem item)
	{
		return false;
	}

	public override double PriceMultiplier(GameItem item, string kind)
	{
		return 1.0;
	}

	public override Visit Chapter(int chapter)
	{
		switch (chapter)
		{
		case 1:
		{
			string round = SaleBlocked(Ammo) == null ? Ammo : AmmoNL;
			Visit visit = new Visit();
			visit.Lines = new string[3]
			{
				L.K("characters.rosen.chapter.meridianBallisticsRosen", "子午线兵工，罗森。", "Meridian Ballistics. Rosen."),
				(DialogueText.Enabled ? DialogueText.Action("dialogue.actions.characters.rosen.chapter.takesOutSentinelMkIII", "拿出一把哨兵3型给你看", "takes out a Sentinel Mk. III to show you") : L.K("characters.rosen.chapter.takesOutSentinelMkIII", "这把是哨兵三型。", "This is the Sentinel Mk. III.")),
				round == AmmoNL
					? L.K("characters.rosen.chapter.justHereLookAroundCheck", "今天就是过来看看，确认一下你这边的资格。看着还不错。我带了几盒橡胶弹，这个不用证。要吗？", "Just here to look around and check what you're cleared to sell. Looks good so far. I brought a couple of boxes of rubber rounds. No permit needed for those. Interested?")
					: AmmoTerms
			};
			visit.Exit = Bye;
			visit.Discount = Disc;
			visit.Stock = new[] { Sentinel, round, round };
			return LicensedOffer(visit);
		}
		case 2:
		{
			Visit visit = new Visit();
			visit.Lines = new string[4]
			{
				L.K("characters.rosen.chapter.peacemakerStandardIssueShowMe", "和平使者，标准军备。枪要按证卖。", "The Peacemaker. Standard issue. Show me the permit if you want one."),
				(DialogueText.Enabled ? L.K("dialogue.actions.characters.rosen.chapter.pointsScarHisLeftCheek", "（指了指左脸那道疤）我身上绝大部分疤痕都是它留下的。", "(points at the scar on his left cheek) Most of my scars came from one of these.") : L.K("characters.rosen.chapter.pointsScarHisLeftCheek", "我身上绝大部分疤痕都是它留下的。", "Most of my scars came from one of these.")),
				L.K("characters.rosen.chapter.soIKnowJustHow", "所以，我知道它有多好用。", "So I know just how well it works."),
				AmmoTerms
			};
			visit.Exit = L.K("characters.rosen.chapter.takeCareSeeAround", "保重，再见。", "Take care. See you around.");
			visit.Discount = Disc;
			string round = SaleBlocked(Ammo) == null ? Ammo : AmmoNL;
			visit.Stock = new[] { Peacemaker, round, round };
			return LicensedOffer(visit);
		}
		case 3:
		{
			Visit visit = new Visit();
			visit.Lines = new string[4]
			{
				(DialogueText.Enabled ? L.K("dialogue.actions.characters.rosen.chapter.heyIPullsOutBig", "嘿。<i>（掏出一把大枪，旁人连忙退开）</i>", "Hey. <i>(pulls out a big gun, sending the bystanders scrambling back)</i>") : L.K("characters.rosen.chapter.heyIPullsOutBig", "嘿。", "Hey there.")),
				L.K("characters.rosen.chapter.rampartDualActionShotgunOne", "「壁垒」，双动式霰弹枪！嘭的一声一切就都结束了。", "The Rampart, a dual-action shotgun! One boom and it's all over."),
				L.K("characters.rosen.chapter.lineCanTurnOutHundreds", "产线一天能出几百把，每把都一模一样。", "The line can turn out hundreds a day. Every last one looks the same."),
				L.K("characters.rosen.chapter.doesMakeRepairsLotEasier", "当然，我承认这使维修方便很多。", "It does make repairs a lot easier, I'll give it that.")
			};
			visit.Exit = Bye;
			visit.Discount = Disc;
			visit.Stock = new string[1] { "@shotgun" };
			return LicensedOffer(visit);
		}
		case 5:
			return ForgeLesson();
		default:
		{
			Visit visit = new Visit();
			visit.Lines = new string[3]
			{
				L.K("characters.rosen.chapter.knowEveryGunCompanyMakes", "你知道吗，公司的每一把枪都有编号。", "You know, every gun the company makes has a serial number."),
				DialogueText.Prefix(L.K("characters.rosen.chapter.theseTwoClearlyDonT", "而这两把显然没有。左轮，猎枪，我自己做的，纯手工打造。", "These two clearly don't. A revolver and a hunting rifle. Made them myself, all by hand."), "dialogue.actions.characters.rosen.chapter.opensOldWoodenCase", "打开一个旧木盒", "opens an old wooden case"),
				L.K("characters.rosen.chapter.securityDoesnTDeserveThem", "治安部配不上它们。我相信你能找到配得上的人。", "Security doesn't deserve them. I trust you'll find someone who does.")
			};
			if (DialogueText.Enabled)
				visit.Lines = visit.Lines.Prepend(L.K("dialogue.actions.characters.rosen.chapter.iNodsI", "<i>（点点头）</i>。", "<i>(nods)</i>")).ToArray();
			visit.Exit = DialogueText.Prefix(L.K("characters.rosen.chapter.takeCareThem", "保养好它们。", "Take care of them."), "dialogue.actions.characters.rosen.chapter.runsHandOverWoodenCase", "摸摸木盒", "runs a hand over the wooden case");
			visit.Discount = Disc;
			visit.Stock = new string[2] { "@rosen_revolver", "@rosen_rifle" };
			return LicensedOffer(visit);
		}
		}
	}

	private static Visit LicensedOffer(Visit visit)
	{
		string[] requirements = visit.Stock.Select(SaleBlocked).Where(reason => reason != null).Distinct().ToArray();
		if (requirements.Length == 0) return visit;
		visit.Stock = visit.Stock.Where(id => SaleBlocked(id) == null).ToArray();
		visit.TalkOnly = visit.Stock.Length == 0;
		visit.Lines = visit.TalkOnly
			? visit.Lines.Append(L.K("characters.rosen.licensedOffer.llNeedRightSalesPermit", "今天带来的枪得有对应的售卖许可才能卖。你先看看就行。", "You'll need the right sales permit for the guns I brought today. For now, just have a look.")).ToArray()
			: visit.Lines.Concat(requirements).ToArray();
		return visit;
	}

	private static Visit ForgeLesson()
	{
		Visit v = new Visit
		{
			Lines = new string[4]
			{
				L.K("characters.rosen.forgeLesson.interestedForgingBoss", "店长，对锻造有兴趣吗？", "Interested in forging, boss?"),
				DialogueText.Prefix(L.K("characters.rosen.forgeLesson.stickHighPurityIngotForge", "把高纯度的金属锭塞进炉子里烧一夜，出来的就是这个。", "Stick a high-purity ingot in the forge overnight and this is what comes out."), "dialogue.actions.characters.rosen.forgeLesson.setsSteelBilletCounter", "把一块钢坯放在柜台上", "sets a steel billet on the counter"),
				L.K("characters.rosen.forgeLesson.iBoughtOneKitToo", "我不小心买多了一套…呃不是，我在传播这门手艺。", "I bought one kit too many by mistake… uh, I mean, I'm passing on the craft."),
				L.K("characters.rosen.forgeLesson.wholeKitSYoursI", $"整套家伙只要{MeridianCo.ForgeFee}₵，还送你三块钢坯，练手足够用了。", (System.FormattableString)$"The whole kit's yours for {MeridianCo.ForgeFee}₵. I'll throw in three steel billets. Plenty to practice with.")
			},
			Exit = L.K("characters.rosen.forgeLesson.takeCareBrother", "保重，兄弟。", "Take care, brother."),
			TalkOnly = true,
			Ask = L.K("characters.rosen.forgeLesson.wantLearn", "学不学？", "Want to learn?")
		};
		v.Choices = new Choice[2]
		{
			new Choice(L.K("characters.rosen.forgeLesson.teachMe", "学！", "Teach me!"), L.K("characters.rosen.forgeLesson.thatSSpiritIfForge", "好样的！炉子坏了找我订新的。", "That's the spirit! If the forge breaks, you can order a new one from me."), () =>
			{
				if (MeridianCo.PayForgeFee())
				{
					v.Gift = new string[1] { "@forge_set" };
				}
				else
				{
					ModLog.Warn("罗森第 5 章：现金不够，改到面板补办");
				}
			}),
			new Choice(L.K("characters.rosen.forgeLesson.maybeAnotherTime", "改天再说吧。", "Maybe another time."), L.K("characters.rosen.forgeLesson.callMeWhenVeMade", "想好了给我打电话。", "Call me when you've made up your mind."), null)
		};
		return v;
	}

	public override Visit Daily(CharacterState s)
	{
		string[] options = Talk;
		List<string> list = new List<string>();
		list.Add(Engine.Any((DialogueText.Enabled ? L.K("dialogue.actions.characters.rosen.daily.meridianRoutineRestockIYawns", "子午线例行补货<i>（哈欠）</i>。", "Meridian. Routine restock. <i>(yawns)</i>") : L.K("characters.rosen.daily.meridianRoutineRestockIYawns", "子午线例行补货。", "Meridian. Routine restock.")), L.K("characters.rosen.daily.rosenSameAsUsual", "罗森。老样子。", "Rosen. Same as usual."), L.K("characters.rosen.daily.restock", "补货。", "Restock.")));
		list.Add(AmmoTerms);
		list.Add(Engine.Any(options));
		List<string> list2 = list;
		string[] ammoPool = new[] { Ammo, Ammo, AmmoAP, AmmoNL }.Where(id => SaleBlocked(id) == null).ToArray();
		List<string> list3 = Engine.Pick(ammoPool, 3, 5).ToList();
		string[] guns = (s.Chapter >= 3 ? new[] { Sentinel, Peacemaker, Bulwark } : new[] { Sentinel, Peacemaker })
			.Where(id => SaleBlocked(id) == null).ToArray();
		if (guns.Length > 0) list3.Add(Engine.Any(guns));
		Visit visit = new Visit
		{
			Exit = Bye,
			Discount = Disc,
			Both = true,
			Wrong = L.K("characters.rosen.daily.materialsOnly", "只收材料。", "Materials only.")
		};
		if (s.Order != null && SaleBlocked(s.Order) == null)
		{
			list3.Add(s.Order);
			list2.Add(DialogueText.Prefix(L.K("characters.rosen.daily.hereSThatHandicraftOrdered", "你订的“手工艺品”。", "Here's that “handicraft” you ordered."), "dialogue.actions.characters.rosen.daily.setsDownWoodenCase", "放下一个木盒", "sets down a wooden case"));
		}
		if (s.Chapter >= 4)
		{
			var choices = new List<Choice>();
			string reply = L.K("characters.rosen.daily.iLlBringByNext", "下周给你带来。手工制作，快不了。", "I'll bring it by next week. I make these by hand. Can't rush it.");
			foreach (var (id, label) in new[]
			{
				(Revolver, L.K("characters.rosen.daily.iLlTakeRevolver", "要把左轮。", "I'll take a revolver.")),
				(Rifle, L.K("characters.rosen.daily.iLlTakeHuntingRifle", "要把猎枪。", "I'll take a hunting rifle."))
			})
			{
				if (SaleBlocked(id) != null) continue;
				choices.Add(new Choice(label, reply, () => { if (SaleBlocked(id) == null) s.Order = id; }));
			}
			if (choices.Count > 0)
			{
				visit.Ask = L.K("characters.rosen.daily.wantOne", "要一把？", "Want one?");
				choices.Add(new Choice(L.K("characters.rosen.daily.noThanks", "不用。", "No thanks."), L.K("characters.rosen.daily.allRight", "……行。", "…All right."), () => s.Order = null));
				visit.Choices = choices.ToArray();
			}
		}
		visit.Lines = list2.ToArray();
		visit.Stock = list3.ToArray();
		visit.Extra = ammoPool;
		return visit;
	}
}
