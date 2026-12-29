// The stickers on the tools that the other players are seen with. The places come from the game's own tools, and
// each place gets the sticker's own picture, material and size, as the game does it (StickerSlot.Initialize).
// The game's StickerSlot itself is never put on these tools: it would show this player's stickers on everyone's.
// A sticker or place that isn't known is left out.
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public sealed class StickerSpot
    {
        public string Place;   // the name of the game's StickerSlotAsset
        public Vector3 At, Size;
        public Quaternion Turn;
        public Material Paint;
    }

    // Tells the others which stickers this player has.
    public sealed class StickerShare
    {
        public static Dictionary<string, string> Pretend;   // tests only: worn instead of the player's own

        Dictionary<string, string> mTold;   // null: they don't know yet
        float mNext;

        public void Again() { mTold = null; }   // someone new doesn't know ours

        public void Update(Session session)
        {
            if (Time.realtimeSinceStartup < mNext) return;
            mNext = Time.realtimeSinceStartup + 1;
            if (session == null || session.State != Link.Connected || session.Others().Length == 0) { mTold = null; return; }
            var mine = Pretend ?? ToolStickers.Mine();
            if (mTold != null && mTold.Count == mine.Count && mine.All(p => { string was; return mTold.TryGetValue(p.Key, out was) && was == p.Value; })) return;
            session.Send(Msg.Stickers, new Stickers { Worn = mine }.ToBytes());
            mTold = new Dictionary<string, string>(mine);
        }
    }

    // What the others wear comes in Receivers.cs: also when this player's own can't be read.
    sealed class StickersFeature : Feature
    {
        readonly Coop mCoop;
        readonly StickerShare mShare = new StickerShare();
        public StickersFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.Stickers;
        public override When Runs => When.Always;
        public override void Begin(int visit) { mShare.Again(); }
        public override void Joined(int player, bool another) { mShare.Again(); }
        public override void Update() { mShare.Update(mCoop.Session); }
    }

    public static class ToolStickers
    {
        static Dictionary<string, StickerAsset> sAll;

        // The places on one of the game's tools, as seen from the part of it that has the shape others are shown.
        public static StickerSpot[] Find(GameObject tool, Transform shape)
        {
            var spots = new List<StickerSpot>();
            foreach (var slot in tool.GetComponentsInChildren<StickerSlot>(true))
            {
                var id = slot.GetId();
                var picture = slot.GetComponent<SpriteRenderer>();
                if (id == null || picture == null) continue;
                var mine = slot.transform.lossyScale;
                var whole = shape.lossyScale;
                spots.Add(new StickerSpot
                {
                    Place = id.name,
                    At = shape.InverseTransformPoint(slot.transform.position),
                    Turn = Quaternion.Inverse(shape.rotation) * slot.transform.rotation,
                    Size = new Vector3(mine.x / whole.x, mine.y / whole.y, mine.z / whole.z),
                    Paint = picture.sharedMaterial
                });
            }
            return spots.ToArray();
        }

        // The stickers on this player's own tools. The profile lists every place, with nothing in the empty ones.
        public static Dictionary<string, string> Mine()
        {
            var mine = new Dictionary<string, string>();
            var profile = PlayerProfileService.Instance == null ? null : PlayerProfileService.Instance.Profile;
            if (profile == null || profile.StickerPlacements == null) return mine;
            foreach (var pair in profile.StickerPlacements) if (pair.Key != null && pair.Value != null) mine[pair.Key.name] = pair.Value.name;
            return mine;
        }

        // Every sticker in the game by name, the shiny ones too.
        public static Dictionary<string, StickerAsset> All()
        {
            if (sAll != null) return sAll;
            if (Main.Instance == null || Main.Instance.MainSettings == null || Main.Instance.MainSettings.StickerSettings == null) return new Dictionary<string, StickerAsset>();   // too early
            var all = new Dictionary<string, StickerAsset>();
            foreach (var collection in Main.Instance.MainSettings.StickerSettings.StickerCollection)
            {
                if (collection == null) continue;
                foreach (var sticker in collection.StickerList)
                {
                    if (sticker == null) continue;
                    all[sticker.name] = sticker;
                    if (sticker.ShinySticker != null) all[sticker.ShinySticker.name] = sticker.ShinySticker;
                }
            }
            return sAll = all;
        }

        // Puts stickers on a tool made by Gear.Make, instead of any it had. Returns how many are shown, or -1 if
        // the game's list of stickers isn't there yet.
        public static int Put(GameObject tool, StickerSpot[] spots, Dictionary<string, string> worn)
        {
            foreach (var old in tool.transform.Cast<Transform>().Where(t => t.name == "sticker").ToArray()) UnityEngine.Object.Destroy(old.gameObject);
            if (spots == null || worn == null || worn.Count == 0) return 0;
            if (All().Count == 0) return -1;
            var shown = 0;
            foreach (var spot in spots)
            {
                string name;
                StickerAsset sticker;
                if (!worn.TryGetValue(spot.Place, out name) || !All().TryGetValue(name, out sticker) || sticker == null || sticker.StickerImage == null) continue;
                var made = new GameObject("sticker");
                made.transform.SetParent(tool.transform, false);
                made.transform.localPosition = spot.At;
                made.transform.localRotation = spot.Turn;
                made.transform.localScale = sticker.Size == null ? spot.Size : Vector3.Scale(spot.Size, sticker.Size.Scale);
                var picture = made.AddComponent<SpriteRenderer>();
                picture.sprite = sticker.StickerImage;
                picture.sharedMaterial = sticker.MaterialOverride != null ? sticker.MaterialOverride : spot.Paint;
                shown++;
            }
            return shown;
        }
    }
}
