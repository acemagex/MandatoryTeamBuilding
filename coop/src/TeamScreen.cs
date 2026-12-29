// The team in the game's own shift breakdown, at the end of a shift: each player's kills, deaths and pay, under it what they salvaged,
// broke and paid for clones, and who did best and worst.
// They are rows on top of the game's list of what was salvaged, made from its own row (docs\design\host-board.md). What they say is in
// TeamRank.cs. If anything here fails they go away again, and the game's screen stands as it always did.
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    static class TeamScreen
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<PostMissionScreen, GameObject> Row = new Private<PostMissionScreen, GameObject>("m_EntryPrefab");
            public static readonly Private<PostMissionScreen, RectTransform> List = new Private<PostMissionScreen, RectTransform>("m_SalvageList");
            public static readonly Private<PostMissionScreen, float> High = new Private<PostMissionScreen, float>("m_EntrySize"), Space = new Private<PostMissionScreen, float>("m_Spacing");
            public static readonly Private<PostMissionScreen, Sprite> Best = new Private<PostMissionScreen, Sprite>("m_PristineBackground"), Worst = new Private<PostMissionScreen, Sprite>("m_DestroyedBackground"), Usual = new Private<PostMissionScreen, Sprite>("m_GoodBackground");
            public static readonly Private<PostMissionSalvageableUIEntry, LocalizedTextMeshProUGUI> Name = new Private<PostMissionSalvageableUIEntry, LocalizedTextMeshProUGUI>("m_ObjectName");
            public static readonly Private<PostMissionSalvageableUIEntry, TextMeshProUGUI> Quality = new Private<PostMissionSalvageableUIEntry, TextMeshProUGUI>("m_QualityText"), Tally = new Private<PostMissionSalvageableUIEntry, TextMeshProUGUI>("m_MassText"), Money = new Private<PostMissionSalvageableUIEntry, TextMeshProUGUI>("m_ValueText");
            public static readonly Private<PostMissionSalvageableUIEntry, Image> Back = new Private<PostMissionSalvageableUIEntry, Image>("m_Background");
            public static readonly Private<PostMissionSalvageableUIEntry, DoozyThemePropertyMod[]> NoQuality = new Private<PostMissionSalvageableUIEntry, DoozyThemePropertyMod[]>("m_NoQuality");
        }

        sealed class Row
        {
            public PostMissionSalvageableUIEntry Entry;
            public TeamLine Says;
            public TextMeshProUGUI Name, Sign;   // Sign: the $ in front of the value, which the game's row always has. Null if it is gone
            public float[] Alphas;               // of the three texts, as the game made them
        }

        static readonly List<Row> sRows = new List<Row>();
        static PostMissionScreen sScreen;   // the game has filled its list, and hasn't emptied it yet
        static float sNext;
        public static int Opened;           // for tests: how often there were rows of the team
        public static ShiftNews TestNews;   // for tests: shown instead of the real one

        public static bool Open { get { return sRows.Count > 0 && sRows[0].Entry != null; } }
        public static string Said { get { return string.Join("; ", sRows.Where(r => r.Entry != null).Select(r => r.Name.text + " | " + Its.Tally.Of(r.Entry).text + " | " + Its.Money.Of(r.Entry).text).ToArray()); } }   // for tests: as it can be read there

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(PostMissionScreen), "UpdateSalvageableEntries", after: "AfterList");
        }

        // The game has made its rows, and the list as high as they need. Ours come in the next frame, as the pay is only known now.
        static void AfterList(PostMissionScreen __instance)
        {
            foreach (var row in sRows) if (row.Entry != null) UnityEngine.Object.Destroy(row.Entry.gameObject);   // it was filled twice
            sRows.Clear(); sScreen = __instance; sNext = 0;
        }

        // Every frame. can: whether the shift is shared at all.
        public static void Update(bool can)
        {
            var news = can ? Campaign.Team() : null;   // in every frame, as it also has to see that a shift is over and the next one has begun
            if (sScreen == null) return;
            if (sRows.Any(r => r.Entry == null)) { sRows.Clear(); sScreen = null; return; }   // the player went on, and the game has emptied the list
            foreach (var row in sRows) if (row.Name.text != row.Says.Name) row.Name.text = row.Says.Name;   // the game may still be looking for the text its own row had
            if (Time.realtimeSinceStartup < sNext) return;
            sNext = Time.realtimeSinceStartup + 0.25f;   // the numbers change while others still work, or tell how their shift ended
            if (news == null) { Close(); return; }
            var lines = Lines(TestNews ?? news);
            if (lines.Length == sRows.Count && lines.Zip(sRows, (a, b) => a.Same(b.Says)).All(same => same)) return;
            if (sRows.Count == 0) Opened++;
            while (sRows.Count > lines.Length) Drop();
            while (sRows.Count < lines.Length) Make();
            for (var i = 0; i < lines.Length; i++) Fill(sRows[i], lines[i]);
        }

        public static TeamLine[] Lines(ShiftNews news) { return TeamRank.Lines(news, Campaign.InCareer, news.Remains, news.RemainsPaid); }   // also for tests

        // Takes the rows away again, also when an error stopped it halfway.
        public static void Close() { while (sRows.Count > 0) Drop(); }

        static void Make()
        {
            var list = Its.List.Of(sScreen);
            var made = UnityEngine.Object.Instantiate(Its.Row.Of(sScreen), list);
            var entry = made.GetComponent<PostMissionSalvageableUIEntry>();
            if (entry == null) { UnityEngine.Object.Destroy(made); throw new MissingComponentException("The game's row has no entry"); }
            made.name = "Ship Co-op team";
            made.transform.localScale = Vector3.one;
            made.transform.SetSiblingIndex(sRows.Count);
            var row = new Row { Entry = entry, Name = Its.Name.Of(entry).TMProText, Says = new TeamLine(), Sign = entry.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t => t.text != null && t.text.Trim() == "$") };
            row.Alphas = Texts(row).Select(t => t.alpha).ToArray();
            sRows.Add(row);
            Taller(1);
        }

        static void Drop()
        {
            var entry = sRows[sRows.Count - 1].Entry;
            sRows.RemoveAt(sRows.Count - 1);
            if (entry == null) return;   // the game has emptied the list
            entry.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(entry.gameObject);
            if (sScreen != null) Taller(-1);
        }

        // As the game works it out for its own.
        static void Taller(int rows)
        {
            var list = Its.List.Of(sScreen);
            list.sizeDelta = new Vector2(list.sizeDelta.x, list.sizeDelta.y + rows * (Its.High.Of(sScreen) + Its.Space.Of(sScreen)));
        }

        static TextMeshProUGUI[] Texts(Row row) { return new[] { row.Name, Its.Tally.Of(row.Entry), Its.Money.Of(row.Entry) }; }

        static void Fill(Row row, TeamLine line)
        {
            row.Says = line;
            Its.Name.Of(row.Entry).ClearLocalizedID(line.Name);   // or the game would look for a text of that name
            Its.Quality.Of(row.Entry).text = "";
            Its.Back.Of(row.Entry).sprite = (line.Look == RowLook.Best ? Its.Best : line.Look == RowLook.Worst ? Its.Worst : Its.Usual).Of(sScreen);
            DoozyUtils.ApplyThemePropertyMods(Its.NoQuality.Of(row.Entry));
            var texts = Texts(row);
            for (var i = 0; i < texts.Length; i++) { OneLine(texts[i]); texts[i].alpha = row.Alphas[i] * (line.Look == RowLook.More ? 0.6f : 1); }
            if (row.Sign != null) row.Sign.gameObject.SetActive(line.Money != "");
            row.Name.text = line.Name; Its.Tally.Of(row.Entry).text = line.Tally; Its.Money.Of(row.Entry).text = line.Money;
        }

        // In smaller letters if it doesn't fit. A player's name is never read as formatting.
        static void OneLine(TextMeshProUGUI text)
        {
            text.richText = false; text.enableWordWrapping = false; text.overflowMode = TextOverflowModes.Ellipsis;
            if (text.enableAutoSizing) return;
            text.fontSizeMax = text.fontSize; text.fontSizeMin = 9; text.enableAutoSizing = true;
        }
    }

    // When it breaks, the game's own shift breakdown is there without the team's rows.
    sealed class TeamScreenFeature : Feature
    {
        readonly Coop mCoop;
        public TeamScreenFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.TeamScreen;
        public override When Runs => When.Always;       // also when the others have gone meanwhile
        public override string WithoutPatches => "The shift breakdown won't say what the team did";
        public override void Patch(PatchSet patches) { TeamScreen.Patch(patches.Of(typeof(TeamScreen))); }
        public override void Late() { TeamScreen.Update(mCoop.Features.IsOn(FeatureId.Pay)); }
        public override void End() { TeamScreen.Close(); }
    }
}
