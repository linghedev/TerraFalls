using System.Linq;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.Ascension;

// Do not unhide hazards, puzzle props or proxy actors that have no monster portrait.
public sealed class FieldBestiary : GlobalNPC
{
    public override void SetBestiary(NPC npc, BestiaryDatabase database, BestiaryEntry entry)
    {
        if (npc.ModNPC is not { } actor || actor.Mod!=Mod
            || actor.GetType().Namespace!=typeof(FieldBestiary).Namespace ||
            entry.Info.Any(e=>e is FlavorTextBestiaryInfoElement)) return;
        string key="Mods.Warhammer40kMod.Bestiary."+actor.Name;
        if (!Language.Exists(key)) return;
        entry.Info.Add(actor is BroodheartMatriarch or BroodheartIncubator
            ? BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Caverns
            : BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface);
        entry.Info.Add(new FlavorTextBestiaryInfoElement(key));
    }
}
