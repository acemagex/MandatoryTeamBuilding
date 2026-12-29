// Where the single cries are in the game's own recordings. Many of those are several cries with breaths between them: "a lot of these feel like multiple scream files appended together, and should be separated" (the owner,
// 2026-12-27). One hit is one cry, so only a stretch of a recording is played. Nothing of the sound is here, only numbers: the game's own for the recording, and from where to where each cry goes. No game code here.
using System;
using System.Globalization;
using System.Linq;

namespace ShipCoop
{
    public sealed class CryCut
    {
        public uint Id; public float From, To;     // seconds
        public float Own, Radio;                   // dB louder than others of its kind: to oneself, and through the radio's filter, which has lifted a soft one already
        public override string ToString() => Hundredths(From) + "-" + Hundredths(To);
        static int Hundredths(float seconds) => (int)Math.Round(seconds * 100);
    }

    public static class CryCuts
    {
        // What is screamed when a limb comes off, and by somebody who is crushed or cut in two. The owner chose the recordings, from any kind, and of those these are the cries of 0.6 s and longer, with six more that they took for the third voice, and two of half a second for the first, which has only two others (2026-12-28). 582899757 was chosen too, and has the same scream as 605908115. One of them can serve its own kind as well.
        // The game's screams for its processor ("death_processor") were used at first, and are in no cry any more: all 46 sound like a machine (the owner, 2026-12-27).
        public static readonly CryCut[] Screams = Read(@"
            231044546 6-67/-2/4 147-199/-5/-7; 132173822 244-308/4/5; 897146781 4-53/-1/-2;
            303213153 1-101/0/4 162-247/4/8; 131589922 2-87/0/5; 632799356 213-285/2/0; 898592520 84-156/2/6;
            1050645407 22-105/3/5 117-215/5/7 249-326/7/9; 235360259 3-89/8/10; 458419354 185-269/7/5; 552960375 142-213/2/2; 662830204 88-182/11/7; 772595857 2-107/2/1; 1034996321 1-81/-2/-3;
            605908115 11-133/0/-2; 221711890 2-62/0/-1 83-147/-2/-2 184-269/3/0; 917496001 2-84/18/13 96-184/22/16;");

        // Of every recording for a wound, a blow, a current, cold and groans that has more than one: the three longest cries in it of 0.3 s and more, or the longest one. A recording that isn't here is one cry. BankTest.exe finds them, with "cuts" (docs\dying.md).
        public static readonly CryCut[] Single = Read(@"
            18968422 66-113 164-229; 26840320 0-54 64-205 264-340; 37394189 0-43; 47002821 1-35; 47999779 1-51 95-132; 48914516 20-49; 55051084 59-89; 62230832 6-67 64-112; 75000222 1-41 123-178; 75548570 0-44 89-139;
            75960278 2-45 64-120; 80312547 35-74; 88948336 2-78 111-151 179-213; 93242419 5-41 75-147 179-230; 95520832 5-37 151-195; 108835058 0-33; 112811894 0-63 128-174; 119543099 0-64; 121666174 20-49; 124970416 5-46;
            126138985 21-62; 127794189 20-49; 129294018 0-33 80-125; 131589922 2-87 109-152 450-489; 132173822 2-35 97-152 244-308; 134107669 5-54 116-174; 145336164 1-43 64-98; 149831646 175-202; 155844663 27-57;
            159131685 33-60; 159555289 32-55; 165860502 4-75 87-142; 168464213 72-129 183-246; 182573444 1-48 93-124 197-242; 186467922 26-66 147-181 246-291; 190273806 4-69 91-135; 190772625 1-21; 192111277 0-51;
            193064173 132-182; 208039194 52-76; 209808228 25-68 97-133 205-247; 216395057 4-44 79-113; 218497269 0-41 75-145; 221711890 3-61 83-147 184-269; 223423339 105-162; 231044546 6-67 81-122 150-202;
            235360259 3-89 90-159 291-328; 235565741 0-57 210-303 301-363; 242816504 7-41; 256465837 2-33; 260282944 132-182; 262046516 7-78; 268194651 3-39 90-122 323-368; 268863107 39-79; 269430385 1-44 102-139 236-282;
            282554900 0-161 165-230; 300269609 0-38 35-75; 303213153 1-101 162-247 304-348; 323635297 0-36 46-100; 338830962 133-182; 355427098 6-60 100-148; 359715615 2-42 39-102 101-160; 362996088 0-72 129-178;
            369415361 34-65 84-120; 376172809 0-37 100-135 152-203; 381917117 3-72 98-169 223-280; 383642741 59-102 135-193; 389007423 6-47 44-83; 395797935 4-48 45-96; 396655215 0-71 68-157; 401116351 0-34;
            403799598 16-79 136-187; 406050013 53-112 129-171; 407863369 41-117 124-223; 409702975 12-44 142-205; 410516831 5-67 74-155; 413122965 0-31 56-96; 417217755 3-39 90-122; 445785713 0-30 56-108;
            445869277 126-162 159-313 313-362; 448421904 10-68 110-154 166-238; 449472112 3-72 98-169 223-280; 458419354 0-42 109-149 185-268; 467675243 13-51 144-199; 468075475 0-48; 473477092 5-32;
            473935607 61-151 193-264; 476866057 13-124 128-207 331-400; 486354855 0-46 63-109 125-187; 486917424 33-60; 489846729 4-73 113-210 275-346; 491942562 3-39; 493357680 10-79 90-120; 496022057 7-47; 513646372 0-24;
            522733017 1-34 83-113; 526816356 4-70 161-201 198-247; 529544075 66-100; 536534923 1-34 71-123 184-223; 538071455 12-62 59-98; 539010710 0-62; 549312420 20-62 114-166 235-281; 552561858 0-54 72-123;
            552960375 15-94 154-226 223-254; 557888467 3-46 75-112 183-225; 565462774 100-133 195-228 260-302; 572891027 0-27; 582246353 45-79 92-138 172-213; 582899757 11-133 130-169; 589777345 0-48; 596001740 105-162;
            596684691 131-165 240-276; 597943577 0-32 92-131; 601876977 16-108 133-221; 605908115 11-133 130-169 233-278; 613364066 2-53 77-108 130-166; 618111607 42-84 87-138; 619588032 2-70 85-202 419-471;
            625810424 0-38 37-69; 625924406 5-51 106-152; 629122612 175-202; 631575735 34-65; 632799356 58-90 121-172 213-285; 638757103 72-109; 640226593 0-52 140-224; 641134697 72-105 152-196 237-283;
            642472009 0-78 75-161 161-215; 662830204 1-45 90-184 234-339; 667993420 0-45; 675350313 229-278; 698946650 16-87 84-173; 702884125 76-114 131-177 245-294; 709077943 1-32 71-115; 710471815 10-49 101-148;
            715327677 23-104 111-166 184-258; 718671817 0-39 164-210 295-364; 732874787 0-42 236-292; 734085528 75-129 210-275; 740627306 5-36 33-105; 747495674 9-46 73-109; 750224990 4-75 87-142 157-210;
            753116017 1-57 194-253 318-357; 753833615 46-110 236-303 306-361; 754879317 10-57; 756318557 100-133 195-228 260-302; 762296249 73-129 151-181 249-295; 772682261 33-64; 789094410 0-31 65-100 125-157;
            793413445 124-159; 814446253 5-29; 843604627 139-182; 854752234 71-99; 868034710 1-25; 869733465 79-152; 885234675 20-71 70-108 266-303; 885992359 175-202; 893901003 5-36 161-205; 897146781 3-39 105-147;
            898080887 2-32; 898592520 1-42 84-156 207-242; 900452289 15-40; 917496001 2-84 96-184 181-213; 920872996 278-348 347-390; 923681626 0-119 116-261; 930814999 5-38; 935687390 40-71 71-118 120-150; 938460085 16-36;
            941045393 0-41 84-130; 941178198 36-74 110-158 215-270; 944698989 0-90; 950291332 3-32; 954983953 2-36 55-104; 955454823 61-131 128-193 228-290; 956599621 5-45; 967661446 4-51 157-206 229-274; 1012480619 30-57;
            1023806739 4-140 225-286; 1024281197 1-33 32-150; 1043082484 42-80 102-140; 1050645407 22-105 117-215 249-326; 1068252269 2-26; 1071253866 126-157;");

        // "231044546 4-66 80-121": the recording, and from where to where, in hundredths of a second. "4-66/12/5": it is 12 dB louder to oneself, and 5 over the radio.
        public static CryCut[] Read(string rows) => rows.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(r => r.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).Where(r => r.Length > 0).SelectMany(r => r.Skip(1).Select(c => One(r[0], c))).ToArray();

        static CryCut One(string id, string text)
        {
            var parts = text.Split('/'); var at = parts[0].Split('-'); if (at.Length != 2 || parts.Length != 1 && parts.Length != 3) throw new FormatException("not a cry: " + id + " " + text);
            float number(string s) => float.Parse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            var cut = new CryCut { Id = uint.Parse(id, NumberStyles.None, CultureInfo.InvariantCulture), From = number(at[0]) / 100, To = number(at[1]) / 100 }; if (parts.Length == 3) { cut.Own = number(parts[1]); cut.Radio = number(parts[2]); }
            if (cut.To - cut.From < 0.1f) throw new FormatException("too short for a cry: " + id + " " + text); return cut;
        }
    }
}
