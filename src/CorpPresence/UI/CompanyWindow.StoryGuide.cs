using System;
using CorpPresence.Malice;
using UnityEngine;

namespace CorpPresence.UI;

internal static partial class CompanyWindow
{
	private static Rect StoryGuideButton => new(_rect.width - 214f, 8f, 170f, 32f);

	private static int _guideStage;
	private static int _guidePage;
	private static string[] _guidePages;
	private static string _guideLocale;
	private static int _currentGuidePage;
	private static GUIStyle _currentGuideStyle;

	private static void ResetStoryGuide()
	{
		_guideStage = 0;
		_guidePage = 0;
		_guidePages = null;
		_guideProgress = null;
		_guideScroll = Vector2.zero;
		_currentGuidePage = -1;
		_currentGuideStyle = null;
	}

	private static GuideProgress _guideProgress;
	private static int _guideDay;
	private static Vector2 _guideScroll;

	private static void OpenGuideProgress()
	{
		_guideStage = 1;
		_guideLocale = L.Locale;
		_guideProgress = StoryGuide.Progress(_company);
		_guideDay = Day;
		_guideScroll = Vector2.zero;
	}

	private static void OpenGuideChapters()
	{
		_guideProgress = StoryGuide.Progress(_company);
		_guideDay = Day;
		_guidePages = StoryGuide.Build(_company);
		_guideLocale = L.Locale;
		_guidePage = _guideProgress.Complete ? _guidePages.Length - 1 : 0;
		_currentGuidePage = -1;
		MarkCurrentGuidePage();
		_guideStage = 2;
		_guideScroll = Vector2.zero;
	}

	private static void DrawStoryGuide()
	{
		bool overview = _guideStage == 1;
		if (_guideLocale != L.Locale || _guideDay != Day)
		{
			if (overview) OpenGuideProgress();
			else OpenGuideChapters();
		}
		float width = _rect.width - 48f;
		GUI.Label(new Rect(24, 16, width - 30, 38), _company.Name + " · " + (overview ? L.K("ui.storyGuide.myProgress", "当前进度", "Current progress") : L.K("ui.storyGuide.modeFull", "章节流程", "Chapter guide")), _theme.Title);
		float bottom = _rect.height - 56f;
		var area = new Rect(24, 70, width, bottom - 84);
		if (overview) DrawProgressRows(area);
		else
		{
			string body = _guidePages[_guidePage];
			var style = _guidePage == _currentGuidePage ? _currentGuideStyle : _theme.Wrap;
			float textWidth = width - 24;
			float height = Mathf.Max(area.height, style.CalcHeight(new GUIContent(body), textWidth) + 12f);
			var content = new Rect(0, 0, textWidth, height);
			_guideScroll = Ui.BeginPanelScrollView(area, _guideScroll, content);
			try { GUI.Label(content, body, style); }
			finally { GUI.EndScrollView(); }
		}

		string services = L.K("ui.storyGuide.backToServices", "返回公司服务", "Back to services");
		if (overview)
		{
			float third = (width - 16) / 3;
			if (Ui.Button(new Rect(24, bottom, third, 36), L.K("ui.storyGuide.allChapters", "查看全部章节（含剧透）", "All chapters (spoilers)"), _theme.BtnStyle)) OpenGuideChapters();
			if (Ui.Button(new Rect(32 + third, bottom, third, 36), L.K("ui.storyGuide.refresh", "刷新进度", "Refresh progress"), _theme.BtnStyle)) OpenGuideProgress();
			if (Ui.Button(new Rect(40 + 2 * third, bottom, third, 36), services, _theme.BtnStyle)) ResetStoryGuide();
			return;
		}
		float button = (width - 84f) / 4f;
		if (Ui.Button(new Rect(24, bottom, button, 36), L.K("ui.storyGuide.previous", "上一章节", "Previous"), _theme.BtnStyle))
			TurnGuidePage(-1);
		GUI.Label(new Rect(24 + button, bottom, 68, 36), $"{_guidePage + 1} / {_guidePages.Length}", _theme.Center);
		if (Ui.Button(new Rect(92 + button, bottom, button, 36), L.K("ui.storyGuide.next", "下一章节", "Next"), _theme.BtnStyle))
			TurnGuidePage(1);
		if (Ui.Button(new Rect(100 + 2 * button, bottom, button, 36), L.K("ui.storyGuide.backProgress", "返回当前进度", "Back to progress"), _theme.BtnStyle)) OpenGuideProgress();
		if (Ui.Button(new Rect(108 + 3 * button, bottom, button, 36), services, _theme.BtnStyle)) ResetStoryGuide();
	}

	private static void DrawProgressRows(Rect area)
	{
		float width = area.width - 24f;
		string yes = L.K("ui.storyGuide.met", "已达成", "Met");
		string no = L.K("ui.storyGuide.unmet", "未达成", "Not met");
		float statusWidth = Mathf.Max(_theme.Small.CalcSize(new GUIContent(yes)).x, _theme.Small.CalcSize(new GUIContent(no)).x) + 29f;
		float titleHeight = Mathf.Max(38f, _theme.Title.CalcHeight(new GUIContent(_guideProgress.Title), width - 26f) + 8f);
		float RowHeight((bool? Met, string Text) row) => Mathf.Max(34f,
			_theme.Wrap.CalcHeight(new GUIContent(row.Text), width - (row.Met.HasValue ? statusWidth : 0f) - 8f) + 14f);
		float height = titleHeight;
		foreach (var row in _guideProgress.Rows) height += RowHeight(row);
		_guideScroll = Ui.BeginPanelScrollView(area, _guideScroll, new Rect(0, 0, width, Mathf.Max(area.height, height)));
		try
		{
			if (_guideProgress.Complete) DrawGuideLamp(2f, 10f, true);
			float left = _guideProgress.Complete ? 22f : 0f;
			GUI.Label(new Rect(left, 0, width - left, titleHeight), _guideProgress.Title, _theme.Title);
			float y = titleHeight;
			foreach (var row in _guideProgress.Rows)
			{
				float h = RowHeight(row);
				float x = 0f;
				if (row.Met.HasValue)
				{
					Ui.Fill(new Rect(0, y, width, 1), _theme.Line);
					bool pass = row.Met.Value;
					DrawGuideLamp(2, y + 12f, pass);
					GUI.Label(new Rect(20, y + 5, statusWidth - 20, h - 6), pass ? yes : no, _theme.Small);
					x = statusWidth;
				}
				GUI.Label(new Rect(x, y + 5, width - x - 8, h - 8), row.Text, _theme.Wrap);
				y += h;
			}
		}
		finally { GUI.EndScrollView(); }
	}

	private static void DrawGuideLamp(float x, float y, bool met)
	{
		Color color = met ? new Color(.12f, .65f, .32f) : new Color(.91f, .28f, .25f);
		Ui.Fill(new Rect(x + 2, y, 8, 12), color);
		Ui.Fill(new Rect(x, y + 2, 12, 8), color);
	}

	private static void TurnGuidePage(int offset)
	{
		_guidePage = (_guidePage + offset + _guidePages.Length) % _guidePages.Length;
		_guideScroll = Vector2.zero;
	}

	private static void MarkCurrentGuidePage()
	{
		int num = _guideProgress.Complete ? 0 : _guideProgress.Chapter;
		_currentGuidePage = ((num > 0 && num <= _guidePages.Length) ? (num - 1) : (-1));
		if (_currentGuidePage >= 0)
		{
			if (_currentGuideStyle == null)
			{
				_currentGuideStyle = new GUIStyle(_theme.Wrap)
				{
					richText = true
				};
			}
			_guidePages[_currentGuidePage] = L.K("ui.storyGuide.currentStep", "<color=#75CF88>● 当前节点</color>  ", "<color=#75CF88>● Current step</color>  ") + _guidePages[_currentGuidePage];
			_guidePage = _currentGuidePage;
		}
	}

}
