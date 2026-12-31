using Terraria.ModLoader;

namespace Warhammer40kMod.Common.Ascension;

public sealed class RegaliaSystem : ModSystem
{
    public override void PostSetupContent()
    {
        RegaliaSlots.Ensure(Mod);
        RegaliaCatalog.ClearRegistry();

        RegisterSet<SealHelm00, SealBody00, SealLegs00>(0);
        RegisterSet<SealHelm01, SealBody01, SealLegs01>(1);
        RegisterSet<SealHelm02, SealBody02, SealLegs02>(2);
        RegisterSet<SealHelm03, SealBody03, SealLegs03>(3);
        RegisterSet<SealHelm04, SealBody04, SealLegs04>(4);
        RegisterSet<SealHelm05, SealBody05, SealLegs05>(5);
        RegisterSet<SealHelm06, SealBody06, SealLegs06>(6);
        RegisterSet<SealHelm07, SealBody07, SealLegs07>(7);
        RegisterSet<SealHelm08, SealBody08, SealLegs08>(8);
        RegisterSet<SealHelm09, SealBody09, SealLegs09>(9);
        RegisterSet<SealHelm10, SealBody10, SealLegs10>(10);
        RegisterSet<SealHelm11, SealBody11, SealLegs11>(11);
        RegisterSet<SealHelm12, SealBody12, SealLegs12>(12);
        RegisterSet<SealHelm13, SealBody13, SealLegs13>(13);
        RegisterSet<SealHelm14, SealBody14, SealLegs14>(14);
        RegisterSet<SealHelm15, SealBody15, SealLegs15>(15);
        RegisterSet<SealHelm16, SealBody16, SealLegs16>(16);
        RegisterSet<SealHelm17, SealBody17, SealLegs17>(17);
        RegisterSet<SealHelm18, SealBody18, SealLegs18>(18);
        RegisterSet<SealHelm19, SealBody19, SealLegs19>(19);
        RegisterSet<SealHelm20, SealBody20, SealLegs20>(20);
        RegisterSet<SealHelm21, SealBody21, SealLegs21>(21);
        RegisterSet<SealHelm22, SealBody22, SealLegs22>(22);
        RegisterSet<SealHelm23, SealBody23, SealLegs23>(23);
        RegisterSet<SealHelm24, SealBody24, SealLegs24>(24);
        RegisterSet<SealHelm25, SealBody25, SealLegs25>(25);
        RegisterSet<SealHelm26, SealBody26, SealLegs26>(26);
        RegisterSet<SealHelm27, SealBody27, SealLegs27>(27);
        RegisterSet<SealHelm28, SealBody28, SealLegs28>(28);
        RegisterSet<SealHelm29, SealBody29, SealLegs29>(29);
        RegisterSet<SealHelm30, SealBody30, SealLegs30>(30);
        RegisterSet<SealHelm31, SealBody31, SealLegs31>(31);
        RegisterSet<SealHelm32, SealBody32, SealLegs32>(32);
        RegisterSet<SealHelm33, SealBody33, SealLegs33>(33);
    }

    public override void Unload()
    {
        RegaliaCatalog.ClearRegistry();
        ArmorySprites.Clear();
        RegaliaSlots.Reset();
    }

    private static void RegisterSet<THelm, TBody, TLegs>(int faction)
        where THelm : ModItem
        where TBody : ModItem
        where TLegs : ModItem
    {
        RegaliaCatalog.RegisterItemType(faction, 0, ModContent.ItemType<THelm>());
        RegaliaCatalog.RegisterItemType(faction, 1, ModContent.ItemType<TBody>());
        RegaliaCatalog.RegisterItemType(faction, 2, ModContent.ItemType<TLegs>());
    }
}

// -----------------------------------------------------------------------------
// 34 Factions x 3 Slots = 102 Wearable Seal Regalia Items (00..33)
// -----------------------------------------------------------------------------

public sealed class SealHelm00 : RegaliaHelmBase { public override int FactionId => 0; }
public sealed class SealBody00 : RegaliaBodyBase { public override int FactionId => 0; }
public sealed class SealLegs00 : RegaliaLegsBase { public override int FactionId => 0; }

public sealed class SealHelm01 : RegaliaHelmBase { public override int FactionId => 1; }
public sealed class SealBody01 : RegaliaBodyBase { public override int FactionId => 1; }
public sealed class SealLegs01 : RegaliaLegsBase { public override int FactionId => 1; }

public sealed class SealHelm02 : RegaliaHelmBase { public override int FactionId => 2; }
public sealed class SealBody02 : RegaliaBodyBase { public override int FactionId => 2; }
public sealed class SealLegs02 : RegaliaLegsBase { public override int FactionId => 2; }

public sealed class SealHelm03 : RegaliaHelmBase { public override int FactionId => 3; }
public sealed class SealBody03 : RegaliaBodyBase { public override int FactionId => 3; }
public sealed class SealLegs03 : RegaliaLegsBase { public override int FactionId => 3; }

public sealed class SealHelm04 : RegaliaHelmBase { public override int FactionId => 4; }
public sealed class SealBody04 : RegaliaBodyBase { public override int FactionId => 4; }
public sealed class SealLegs04 : RegaliaLegsBase { public override int FactionId => 4; }

public sealed class SealHelm05 : RegaliaHelmBase { public override int FactionId => 5; }
public sealed class SealBody05 : RegaliaBodyBase { public override int FactionId => 5; }
public sealed class SealLegs05 : RegaliaLegsBase { public override int FactionId => 5; }

public sealed class SealHelm06 : RegaliaHelmBase { public override int FactionId => 6; }
public sealed class SealBody06 : RegaliaBodyBase { public override int FactionId => 6; }
public sealed class SealLegs06 : RegaliaLegsBase { public override int FactionId => 6; }

public sealed class SealHelm07 : RegaliaHelmBase { public override int FactionId => 7; }
public sealed class SealBody07 : RegaliaBodyBase { public override int FactionId => 7; }
public sealed class SealLegs07 : RegaliaLegsBase { public override int FactionId => 7; }

public sealed class SealHelm08 : RegaliaHelmBase { public override int FactionId => 8; }
public sealed class SealBody08 : RegaliaBodyBase { public override int FactionId => 8; }
public sealed class SealLegs08 : RegaliaLegsBase { public override int FactionId => 8; }

public sealed class SealHelm09 : RegaliaHelmBase { public override int FactionId => 9; }
public sealed class SealBody09 : RegaliaBodyBase { public override int FactionId => 9; }
public sealed class SealLegs09 : RegaliaLegsBase { public override int FactionId => 9; }

public sealed class SealHelm10 : RegaliaHelmBase { public override int FactionId => 10; }
public sealed class SealBody10 : RegaliaBodyBase { public override int FactionId => 10; }
public sealed class SealLegs10 : RegaliaLegsBase { public override int FactionId => 10; }

public sealed class SealHelm11 : RegaliaHelmBase { public override int FactionId => 11; }
public sealed class SealBody11 : RegaliaBodyBase { public override int FactionId => 11; }
public sealed class SealLegs11 : RegaliaLegsBase { public override int FactionId => 11; }

public sealed class SealHelm12 : RegaliaHelmBase { public override int FactionId => 12; }
public sealed class SealBody12 : RegaliaBodyBase { public override int FactionId => 12; }
public sealed class SealLegs12 : RegaliaLegsBase { public override int FactionId => 12; }

public sealed class SealHelm13 : RegaliaHelmBase { public override int FactionId => 13; }
public sealed class SealBody13 : RegaliaBodyBase { public override int FactionId => 13; }
public sealed class SealLegs13 : RegaliaLegsBase { public override int FactionId => 13; }

public sealed class SealHelm14 : RegaliaHelmBase { public override int FactionId => 14; }
public sealed class SealBody14 : RegaliaBodyBase { public override int FactionId => 14; }
public sealed class SealLegs14 : RegaliaLegsBase { public override int FactionId => 14; }

public sealed class SealHelm15 : RegaliaHelmBase { public override int FactionId => 15; }
public sealed class SealBody15 : RegaliaBodyBase { public override int FactionId => 15; }
public sealed class SealLegs15 : RegaliaLegsBase { public override int FactionId => 15; }

public sealed class SealHelm16 : RegaliaHelmBase { public override int FactionId => 16; }
public sealed class SealBody16 : RegaliaBodyBase { public override int FactionId => 16; }
public sealed class SealLegs16 : RegaliaLegsBase { public override int FactionId => 16; }

public sealed class SealHelm17 : RegaliaHelmBase { public override int FactionId => 17; }
public sealed class SealBody17 : RegaliaBodyBase { public override int FactionId => 17; }
public sealed class SealLegs17 : RegaliaLegsBase { public override int FactionId => 17; }

public sealed class SealHelm18 : RegaliaHelmBase { public override int FactionId => 18; }
public sealed class SealBody18 : RegaliaBodyBase { public override int FactionId => 18; }
public sealed class SealLegs18 : RegaliaLegsBase { public override int FactionId => 18; }

public sealed class SealHelm19 : RegaliaHelmBase { public override int FactionId => 19; }
public sealed class SealBody19 : RegaliaBodyBase { public override int FactionId => 19; }
public sealed class SealLegs19 : RegaliaLegsBase { public override int FactionId => 19; }

public sealed class SealHelm20 : RegaliaHelmBase { public override int FactionId => 20; }
public sealed class SealBody20 : RegaliaBodyBase { public override int FactionId => 20; }
public sealed class SealLegs20 : RegaliaLegsBase { public override int FactionId => 20; }

public sealed class SealHelm21 : RegaliaHelmBase { public override int FactionId => 21; }
public sealed class SealBody21 : RegaliaBodyBase { public override int FactionId => 21; }
public sealed class SealLegs21 : RegaliaLegsBase { public override int FactionId => 21; }

public sealed class SealHelm22 : RegaliaHelmBase { public override int FactionId => 22; }
public sealed class SealBody22 : RegaliaBodyBase { public override int FactionId => 22; }
public sealed class SealLegs22 : RegaliaLegsBase { public override int FactionId => 22; }

public sealed class SealHelm23 : RegaliaHelmBase { public override int FactionId => 23; }
public sealed class SealBody23 : RegaliaBodyBase { public override int FactionId => 23; }
public sealed class SealLegs23 : RegaliaLegsBase { public override int FactionId => 23; }

public sealed class SealHelm24 : RegaliaHelmBase { public override int FactionId => 24; }
public sealed class SealBody24 : RegaliaBodyBase { public override int FactionId => 24; }
public sealed class SealLegs24 : RegaliaLegsBase { public override int FactionId => 24; }

public sealed class SealHelm25 : RegaliaHelmBase { public override int FactionId => 25; }
public sealed class SealBody25 : RegaliaBodyBase { public override int FactionId => 25; }
public sealed class SealLegs25 : RegaliaLegsBase { public override int FactionId => 25; }

public sealed class SealHelm26 : RegaliaHelmBase { public override int FactionId => 26; }
public sealed class SealBody26 : RegaliaBodyBase { public override int FactionId => 26; }
public sealed class SealLegs26 : RegaliaLegsBase { public override int FactionId => 26; }

public sealed class SealHelm27 : RegaliaHelmBase { public override int FactionId => 27; }
public sealed class SealBody27 : RegaliaBodyBase { public override int FactionId => 27; }
public sealed class SealLegs27 : RegaliaLegsBase { public override int FactionId => 27; }

public sealed class SealHelm28 : RegaliaHelmBase { public override int FactionId => 28; }
public sealed class SealBody28 : RegaliaBodyBase { public override int FactionId => 28; }
public sealed class SealLegs28 : RegaliaLegsBase { public override int FactionId => 28; }

public sealed class SealHelm29 : RegaliaHelmBase { public override int FactionId => 29; }
public sealed class SealBody29 : RegaliaBodyBase { public override int FactionId => 29; }
public sealed class SealLegs29 : RegaliaLegsBase { public override int FactionId => 29; }

public sealed class SealHelm30 : RegaliaHelmBase { public override int FactionId => 30; }
public sealed class SealBody30 : RegaliaBodyBase { public override int FactionId => 30; }
public sealed class SealLegs30 : RegaliaLegsBase { public override int FactionId => 30; }

public sealed class SealHelm31 : RegaliaHelmBase { public override int FactionId => 31; }
public sealed class SealBody31 : RegaliaBodyBase { public override int FactionId => 31; }
public sealed class SealLegs31 : RegaliaLegsBase { public override int FactionId => 31; }

public sealed class SealHelm32 : RegaliaHelmBase { public override int FactionId => 32; }
public sealed class SealBody32 : RegaliaBodyBase { public override int FactionId => 32; }
public sealed class SealLegs32 : RegaliaLegsBase { public override int FactionId => 32; }

public sealed class SealHelm33 : RegaliaHelmBase { public override int FactionId => 33; }
public sealed class SealBody33 : RegaliaBodyBase { public override int FactionId => 33; }
public sealed class SealLegs33 : RegaliaLegsBase { public override int FactionId => 33; }
