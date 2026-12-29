// The crew on the job board: a strip with CREW and a card for each player, made of the game's own ship card, in the column at the right of
// a ship's page. READY has the colours of the ship that is selected there, the others those of the rest. The column begins below them, so
// the game's arrows get shorter, and the list of the story's truck smaller.
using System;
using System.Collections.Generic;
using BBI.Unity.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    sealed class CrewCards : CrewPlace
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<JobBoardScreenController, ShipCardController> InBay = new Private<JobBoardScreenController, ShipCardController>("m_CurrentShipCardController");
            public static readonly Private<JobBoardScreenController, GameObject> Ship = new Private<JobBoardScreenController, GameObject>("m_RegularShipContentContainer"), Story = new Private<JobBoardScreenController, GameObject>("m_IndustrialActionContentContainer");
            public static readonly Private<JobBoardScreenController, GameObject> Empty = new Private<JobBoardScreenController, GameObject>("m_EmptyBayShipContentContainer"), Training = new Private<JobBoardScreenController, GameObject>("m_TrainingShipContentContainer");
            public static readonly Private<JobBoardScreenController, SpaceTruckHabJobBoardWidgetController> Truck = new Private<JobBoardScreenController, SpaceTruckHabJobBoardWidgetController>("m_SpaceTruckWidget");
            public static readonly Private<ShipCardController, List<ShipCardController.CardTypeStyleMods>> Styles = new Private<ShipCardController, List<ShipCardController.CardTypeStyleMods>>("m_CardTypeStyleMods");
            public static readonly Private<ShipCardController, GameObject> Header = new Private<ShipCardController, GameObject>("m_CurrentShipHeader"), Shade = new Private<ShipCardController, GameObject>("m_DarkOverlay");
            public static readonly Private<ShipCardController, TextMeshProUGUI> Called = new Private<ShipCardController, TextMeshProUGUI>("m_ShipNameField");
            public static readonly Private<ShipCardController, LocalizedTextMeshProUGUI> Kind = new Private<ShipCardController, LocalizedTextMeshProUGUI>("m_ShipArchetypeField");
        }

        // One of the board's pages, with its column at the right if it has one, and how the game has that.
        sealed class Page
        {
            public GameObject Part;
            public float Wide;                           // of the cards on a page without a column
            public VerticalLayoutGroup Column, Arrows;
            public RectOffset ColumnWas, ArrowsWas;
            public GameObject[] Arms;                    // the pictures that the arrows are made of
            public RectTransform Truck;                  // the list of the story's truck. The game shows it in place of the arrows
            public Vector2 TruckWas;
            public VerticalLayoutGroup TruckNeeds;       // how high it is
            public LayoutElement TruckAsks;              // ours: what the column hears of that
            public bool HasTruck => Truck != null && Truck.gameObject.activeSelf;
        }

        sealed class Row
        {
            public GameObject Part, Shade;
            public TextMeshProUGUI Name, Line, Tag;      // Name: null on a small one, where Line has the name and Tag the state
            public List<DoozyThemePropertyMod> Ready, Not;
            public int Player = -1;
        }

        const float StripHigh = 41, First = 46, High = 92, Step = 104, SmallHigh = 36, SmallStep = 40, Gap = 12;
        static readonly Color sAmber = new Color32(0xE7, 0xBA, 0x29, 0xFF), sGrey = new Color32(0xC4, 0xC4, 0xC4, 0xFF);   // the game's own, on the same cards

        JobBoardScreenController mBoard;
        ShipCardController mCard;                        // what ours are copies of
        readonly List<Page> mPages = new List<Page>();
        readonly List<Row> mRows = new List<Row>();
        RectTransform mBlock;
        Page mPage, mIn;                                 // mPage: the one that was looked at last. mIn: whose column makes room now
        bool mSmall, mNews;
        float mHigh;

        public override string Name => "crew's cards";
        public string Says => mBlock == null || !mBlock.gameObject.activeInHierarchy ? "" : string.Join("; ", mRows.ConvertAll(r => (r.Name == null ? "" : r.Name.text + " ") + r.Line.text + (r.Tag.text == "" ? "" : " " + r.Tag.text)).ToArray());   // for tests

        // For tests: what the game has in that column begins below them.
        public bool Fits
        {
            get
            {
                foreach (var row in mRows) { var state = row.Name == null ? row.Tag : row.Line; if (state.rectTransform.rect.width + 1 < state.preferredWidth) return false; }   // a name may end in dots, but not whether they are ready
                if (mIn == null || mIn.Column == null) return mIn != null;
                if (mSmall && mIn.TruckNeeds.preferredHeight * mIn.Truck.localScale.y > mIn.Truck.rect.height + 1) return false;
                var below = mSmall ? mIn.Truck.gameObject : Array.Find(mIn.Arms, a => a.activeSelf);
                if (below == null) return true;
                var ours = new Vector3[4]; var its = new Vector3[4]; mBlock.GetWorldCorners(ours); ((RectTransform)below.transform).GetWorldCorners(its);
                return mBlock.parent.InverseTransformPoint(ours[0]).y >= mBlock.parent.InverseTransformPoint(its[1]).y - 1;
            }
        }

        public static void Patch(PatchSet patches) { patches.Needs(typeof(Its)); }

        protected override bool Found => mBoard != null;

        protected override bool Look()
        {
            mPages.Clear(); mRows.Clear(); mBlock = null; mPage = mIn = null;
            var board = HabCrew.InScene<JobBoardScreenController>();
            if (board == null) return false;
            mCard = There(Its.InBay.Of(board), "card of the ship in the bay");
            There(Its.Header.Of(mCard), "strip on the card of the ship in the bay"); There(Its.Called.Of(mCard), "name on a ship's card");
            There(Its.Kind.Of(mCard), "second line on a ship's card"); There(Its.Shade.Of(mCard), "shade on a ship's card"); There(Style(mCard), "colours for a ship's card");
            var ship = WithColumn(There(Its.Ship.Of(board), "page of a ship"));
            ship.Truck = (RectTransform)There(Its.Truck.Of(board), "list of the truck").transform; ship.TruckWas = ship.Truck.pivot;
            ship.TruckNeeds = There(ship.Truck.GetComponent<VerticalLayoutGroup>(), "layout of the list of the truck");
            mPages.Add(ship);
            mPages.Add(WithColumn(There(Its.Story.Of(board), "page of a ship of the story")));
            mPages.Add(new Page { Part = There(Its.Empty.Of(board), "page of the empty bay"), Wide = 392 });
            mPages.Add(new Page { Part = There(Its.Training.Of(board), "page of the training"), Wide = 340 });   // no more is free there
            mBoard = board;   // last: until then nothing was found
            return true;
        }

        static Page WithColumn(GameObject part)
        {
            var column = There(There(part.transform.Find("Right Side Container"), "column on a ship's page").GetComponent<VerticalLayoutGroup>(), "layout of the column on a ship's page");
            var arrows = There(There(column.transform.Find("Chevrons Container"), "arrows on a ship's page").GetComponent<VerticalLayoutGroup>(), "layout of the arrows on a ship's page");
            var page = new Page { Part = part, Column = column, Arrows = arrows, ColumnWas = Same(column.padding), ArrowsWas = Same(arrows.padding), Arms = new GameObject[arrows.transform.childCount] };
            for (var i = 0; i < page.Arms.Length; i++) page.Arms[i] = arrows.transform.GetChild(i).gameObject;
            return page;
        }

        static RectOffset Same(RectOffset o) { return new RectOffset(o.left, o.right, o.top, o.bottom); }
        static ShipCardController.CardTypeStyleMods Style(ShipCardController card) { return Its.Styles.Of(card)?.Find(s => s.CardType == ShipCardController.ShipCardType.CurrentShip); }

        protected override void Keep(CrewSeen seen, bool news)
        {
            mNews |= news;
            if (!CrewScreens.Board.Open) return;
            var page = mPages.Find(p => p.Part.activeInHierarchy);
            var small = page != null && page.HasTruck;
            if (mNews || page != mPage || small != mSmall)
            {
                mNews = false;
                var rows = page == null ? new CrewRow[0] : CrewWords.Rows(seen);
                if (small != mSmall || mRows.Count != rows.Length) Clear();
                mPage = page; mSmall = small;
                if (mIn != null && (mIn != page || rows.Length == 0)) { Undo(mIn); mIn = null; }
                if (rows.Length > 0) Show(page, rows);
                else if (mBlock != null) mBlock.gameObject.SetActive(false);
            }
            if (mIn != null) MakeRoom(mIn);
        }

        void Show(Page page, CrewRow[] rows)
        {
            if (mBlock == null)
            {
                mBlock = Ui.Rect(page.Part.transform, "Ship Co-op crew");
                mBlock.gameObject.layer = page.Part.layer;
                mBlock.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                Put(GameCopy.Of(mCard.gameObject, mBlock, "Ship Co-op strip", Strip), 0, StripHigh);
            }
            Place(page);
            if (mRows.Count == 0) for (var i = 0; i < rows.Length; i++) mRows.Add(Make(First + i * (mSmall ? SmallStep : Step)));
            for (var i = 0; i < rows.Length; i++) Write(mRows[i], rows[i]);
            mHigh = First + (rows.Length - 1) * (mSmall ? SmallStep : Step) + (mSmall ? SmallHigh : High);
            mBlock.sizeDelta = new Vector2(mBlock.sizeDelta.x, mHigh);
            mBlock.gameObject.SetActive(true);
            mIn = page;
        }

        // At the top right of the page, where its column begins. The pages without one are as wide as the ship's.
        void Place(Page page)
        {
            var to = page.Column == null ? page.Part.transform : page.Column.transform;
            if (mBlock.parent != to) mBlock.SetParent(to, false);
            mBlock.SetAsLastSibling();
            mBlock.pivot = mBlock.anchorMax = Vector2.one;
            mBlock.anchorMin = new Vector2(page.Column == null ? 1 : 0, 1);
            mBlock.anchoredPosition = page.Column == null ? new Vector2(-1, 10) : new Vector2(-page.ColumnWas.right, -page.ColumnWas.top);
            mBlock.sizeDelta = new Vector2(page.Column == null ? page.Wide : -page.ColumnWas.horizontal, mBlock.sizeDelta.y);
        }

        static void Put(GameObject part, float y, float high)
        {
            var at = (RectTransform)part.transform;
            at.anchorMin = new Vector2(0, 1); at.anchorMax = Vector2.one; at.pivot = new Vector2(0.5f, 1);
            at.anchoredPosition = new Vector2(0, -y); at.sizeDelta = new Vector2(0, high);
            part.SetActive(true);
        }

        static void Strip(GameObject part)
        {
            var card = part.GetComponent<ShipCardController>(); var header = Its.Header.Of(card);
            DoozyUtils.ApplyThemePropertyMods(Style(card).SelectedStateMods);
            GameCopy.Only(part.transform, header.transform);
            Tall(header, StripHigh);
            There(header.GetComponentInChildren<TextMeshProUGUI>(true), "text on the strip of a ship's card").text = CrewWords.Title;
        }

        static void Tall(GameObject part, float high)
        {
            var element = part.GetComponent<LayoutElement>(); if (element == null) element = part.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = high;
        }

        Row Make(float y)
        {
            var row = new Row();
            row.Part = GameCopy.Of(mCard.gameObject, mBlock, "Ship Co-op player", part => Shape(row, part, mSmall));
            Put(row.Part, y, mSmall ? SmallHigh : High);
            return row;
        }

        // Of the ship's card the name, the dashed line and what is below it. A small one has only that last line.
        static void Shape(Row row, GameObject part, bool small)
        {
            var card = part.GetComponent<ShipCardController>(); var style = Style(card);
            row.Ready = style.SelectedStateMods; row.Not = style.UnselectedStateMods;
            row.Shade = Its.Shade.Of(card);
            var name = Its.Called.Of(card); row.Line = Its.Kind.Of(card).TMProText;
            var content = name.transform.parent;
            var dashes = There(content.Find("Dashed line"), "dashed line on a ship's card");
            var around = row.Line.GetComponentsInParent<HorizontalLayoutGroup>(true);
            var line = There(around.Length == 0 ? null : around[0], "row for the second line on a ship's card");
            if (small)
            {
                row.Line.font = name.font; row.Line.fontSharedMaterial = name.fontSharedMaterial;
                GameCopy.Only(part.transform, row.Line.transform, row.Shade.transform);
                line.padding = new RectOffset();
                var inside = There(content.GetComponent<VerticalLayoutGroup>(), "layout of a ship's card");
                inside.padding = new RectOffset(inside.padding.left, inside.padding.right, 2, 2);
            }
            else
            {
                row.Name = name; name.richText = false;
                GameCopy.Only(part.transform, name.transform, dashes, row.Line.transform, row.Shade.transform);
            }
            GameCopy.Plain(row.Line, TextAlignmentOptions.MidlineLeft);
            Tall(row.Line.gameObject, small ? 22 : 26);
            row.Tag = UnityEngine.Object.Instantiate(row.Line.gameObject, line.transform, false).GetComponent<TextMeshProUGUI>();
            row.Tag.name = "Ship Co-op tag";
            row.Tag.alignment = TextAlignmentOptions.MidlineRight; row.Tag.fontSize = 18;
            row.Tag.GetComponent<LayoutElement>().flexibleWidth = 0;
        }

        void Write(Row row, CrewRow says)
        {
            var ready = says.Is == Standing.Ready;
            DoozyUtils.ApplyThemePropertyMods(ready ? row.Ready : row.Not);
            row.Shade.SetActive(!ready);
            if (row.Name != null) row.Name.text = says.Name;
            row.Line.text = row.Name == null ? says.Name : says.Says;
            row.Tag.text = row.Name == null ? says.Says : says.Tag;
            row.Tag.GetComponent<LayoutElement>().minWidth = Mathf.Ceil(row.Tag.preferredWidth) + 2;   // the name beside it gives way
            var state = row.Name == null ? row.Tag : row.Line; var other = row.Name == null ? row.Line : row.Tag;
            state.color = ready ? sAmber : sGrey; other.color = ready ? Color.white : sGrey;
            if (row.Player == says.Player) return;
            row.Player = says.Player;
            HabCrew.Diamonds(row.Part.transform, new[] { says.Player });
        }

        // In every frame, as the game switches between the arrows and the truck, and the page has its size only once it was laid out.
        void MakeRoom(Page page)
        {
            if (page.Column == null) return;
            if (mSmall) AskNothing(page);
            var top = page.ColumnWas.top + Mathf.RoundToInt(mHigh + Gap);
            if (page.Column.padding.top != top) page.Column.padding = new RectOffset(page.ColumnWas.left, page.ColumnWas.right, top, page.ColumnWas.bottom);
            var all = ((RectTransform)page.Column.transform).rect.height; var free = all - top - page.ColumnWas.bottom;
            if (free <= 0) return;   // not laid out yet
            if (mSmall)
            {
                if (page.Arrows.padding.top != page.ArrowsWas.top) page.Arrows.padding = Same(page.ArrowsWas);   // from the large cards
                if (page.Truck.pivot.y != 1) { page.Truck.pivot = new Vector2(0.5f, 1); LayoutRebuilder.MarkLayoutForRebuild((RectTransform)page.Column.transform); }
                var has = page.Truck.rect.height; var needs = page.TruckNeeds.preferredHeight;   // what the column gave it, however small it is drawn
                if (has <= 0) return;
                var size = needs > has ? has / needs : 1;
                if (Mathf.Abs(page.Truck.localScale.x - size) > 0.001f) page.Truck.localScale = new Vector3(size, size, 1);
                return;
            }
            // The arrows keep their size, or nearly: as many from the bottom as there is room for.
            var around = page.ArrowsWas.vertical; var one = (all - page.ColumnWas.vertical - around) / page.Arms.Length;
            if (one <= 0) return;
            var room = free - around; var many = Mathf.Clamp(Mathf.FloorToInt(room / one + 0.15f), 0, page.Arms.Length);
            for (var i = 0; i < page.Arms.Length; i++) { var on = i >= page.Arms.Length - many; if (page.Arms[i].activeSelf != on) page.Arms[i].SetActive(on); }
            var above = page.ArrowsWas.top + Mathf.Max(0, Mathf.RoundToInt(room - many * one));
            if (page.Arrows.padding.top != above) page.Arrows.padding = new RectOffset(page.ArrowsWas.left, page.ArrowsWas.right, above, page.ArrowsWas.bottom);
        }

        // A layout counts the height of the truck's list as it is, however small it is drawn. With the cards above it that was more than the screen has, and
        // the whole board grew out of it, over its own header. So the list asks for nothing, gets what is free, and is drawn as small as that.
        static void AskNothing(Page page)
        {
            if (page.TruckAsks == null) { page.TruckAsks = page.Truck.gameObject.AddComponent<LayoutElement>(); page.TruckAsks.minHeight = page.TruckAsks.preferredHeight = 0; page.TruckAsks.flexibleHeight = 10000; }   // the box of the arrows stays on beside it, and would get half
            if (!page.TruckAsks.enabled) page.TruckAsks.enabled = true;
        }

        // The column as the game has it.
        static void Undo(Page page)
        {
            if (page.Column == null) return;   // it has none, or the Hab is gone
            page.Column.padding = Same(page.ColumnWas); page.Arrows.padding = Same(page.ArrowsWas);
            if (!page.HasTruck) foreach (var arm in page.Arms) if (arm != null) arm.SetActive(true);
            if (page.TruckAsks != null) page.TruckAsks.enabled = false;
            if (page.Truck != null) { page.Truck.pivot = page.TruckWas; page.Truck.localScale = Vector3.one; }
        }

        void Clear()
        {
            foreach (var row in mRows) if (row.Part != null) UnityEngine.Object.Destroy(row.Part);
            mRows.Clear();
        }

        protected override void GiveBack()
        {
            if (mIn != null) Undo(mIn);
            mPage = mIn = null; mNews = true;
            mRows.Clear();
            if (mBlock != null) UnityEngine.Object.Destroy(mBlock.gameObject);
            mBlock = null;
        }
    }
}
