// What the owner chose about the co-op menu (docs\design\co-op-menu.md, "What the owner chose"), each in one place. Where the other answer is
// built too, turning the line is all it takes. The rest says what it would need.
using System;

namespace ShipCoop
{
    public static class CoopChoices
    {
        // 1. CO-OP stands in the main menu after the choice of a career. Also on the page with the careers: one more MenuPlace for CoopScreens, with
        // the button of that page that it is made from.

        // 2. CO-OP and SHIP BUILDER both in the column. That button is the other mod's to add. What ours does for it is Gap, below. If it stays in its own list, nothing changes here.

        // 3. The home network stays in F8. On the page it would be four more rows in CoopWords.Alone, and a field to type in, which these pages of the game don't have.

        // 4. The crew as rows. As cards it would be another shape of CoopWords.Crew, and MenuPage would have to draw it.

        // 5. Whether it asks before DISCONNECT and END SESSION. Both answers are built.
        public static readonly bool AsksFirst = true;

        // 6. Whether F8 opens for everybody. False: only with TestMenu in the settings file, and always when this page is broken. Both answers are built.
        public static readonly bool F8ForAll = true;

        // 7. Whether the crew's line also stands at the CO-OP button in the main menu, while hosting or connected. Both answers are built.
        public static readonly bool LineInMainMenu = false;

        const float Button = 36, Usual = 12, Room = 10 * Button + 9 * 6;   // of the main menu's column: ten buttons with gaps of 6 still end above the bottom of the screen

        // The gap between the buttons of the main menu's column, with so many of them.
        public static float Gap(int buttons) => buttons < 2 ? Usual : Math.Max(0, Math.Min(Usual, (float)Math.Floor((Room - buttons * Button) / (buttons - 1))));
    }
}
