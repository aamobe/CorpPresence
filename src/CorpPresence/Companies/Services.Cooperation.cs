using System;

namespace CorpPresence;

internal static partial class Services
{
	public static void AddCoop(Company c, double points, string why)
	{
		CompanyState companyState = Companies.StateOf(c);
		if (companyState == null || points <= 0.0 || companyState.Coop >= 100)
		{
			return;
		}
		double rate = c is DavreCo ? 1.8 : 1.0;
		points *= rate;
		if (Settings.CoopDailyCap && why != StoryReason)
		{
			if (companyState.CoopGainDay != Day)
			{
				companyState.CoopGainDay = Day;
				companyState.CoopGainToday = 0.0;
			}
			points = Math.Min(points, 10.0 * rate - companyState.CoopGainToday);
			if (points <= 0.0)
			{
				return;
			}
			companyState.CoopGainToday += points;
		}
		int coop = companyState.Coop;
		companyState.CoopFraction += points;
		int num = (int)Math.Floor(companyState.CoopFraction);
		if (num > 0)
		{
			companyState.CoopFraction -= num;
			companyState.Coop = Math.Min(100, companyState.Coop + num);
			try { ModLog.Info($"{c.Name}合作度 {coop} → {companyState.Coop}（{why}）"); } catch { }
		}
	}
}
