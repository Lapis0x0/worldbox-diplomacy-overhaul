# Diplomacy Overhaul 外交大修

English | [中文](README.zh-CN.md)

<img src="preview.png" alt="Diplomacy Overhaul" width="320">

The mandate of Heaven is not forever.

In Diplomacy Overhaul, great powers grant lands to royal relatives and press their neighbors into submission. Overlords and vassals fight side by side, and over time their ties may grow into provinces or end in independence. Every kingdom has its own form of government and its own parliament, where families form blocs, vie for power, and decide its policies and where the military budget goes. Finances sustain the central guard and public works across the realm, while endless wars and unpaid troops can bring an empire down from within. Dynasties rise and fall with the mood of their people and the course of their wars, growing from new foundations to their prime, then sliding toward collapse through decay, factional strife and coups. A dynasty that survives rebellion carries its wounds forward; after a change of dynasty, everything begins again.

You can watch these changes unfold on their own, or command armies and use powers to intervene.

- Steam Workshop: https://steamcommunity.com/sharedfiles/filedetails/?id=3817246294
- Requires: [NeoModLoader](https://github.com/WorldBoxOpenMods/ModLoader)
- Player guide: [all chapters](#player-guide)
- Fully localized in English and Chinese; follows the game's language setting

## More Than Conquest and Collapse

Great powers no longer have to rule everything directly. They grant newly won lands they can't govern, and cities taken back from rebels, to vassals, and send envoys to demand that weak neighbors submit. Overlords and vassals go to war together, expanding or holding off enemies side by side; when a rebellion breaks out inside a vassal, the overlord sends troops to help.

Vassal ties change over time. A vassal that has been loyal for long enough may grow into a Province of its overlord and finally be absorbed into direct rule; a fief held by a royal relative may become a Hereditary Province. A vassal that no longer wants to serve may plot for independence.

## Kingdoms Have Politics

Every kingdom has a parliament. Families win seats from the cities they hold, vote by their own stance, and set the kingdom's domestic, military and diplomatic policies. Each mix of policies forms a different **regime**, the system the kingdom actually runs by, and the parliament takes a matching name. Families court one another and form **blocs**. When the two largest blocs turn hostile, parliament falls into **factional strife**: government stalls, and at worst it ends in a dissolved parliament, civil war or a military coup.

<img src="docs/images/parliament.png" alt="Parliament window" width="720">

A kingdom can be a Kingdom or an Empire, or a Republic, Merchant Republic or Military Republic. A new nation's government follows the leanings of its culture, and an existing one does not stay fixed.

Republics elect their leader at regular intervals. Changes of dynasty play out as **situations**: a throne left empty when the royal line dies out, a regent ruling in the name of a weak new monarch, a republic at its prime debating a crown, a general pressing the court in chaotic times or over unpaid pay. These upheavals play out in parliament over several years, as the families take sides according to their stances and interests and together decide how the situation turns out.

You can follow the policy votes in parliament, see candidates, the line of succession and family lands in the Elections & Offices window, and set a family's political stance directly in the clan editor.

<img src="docs/images/election.png" alt="Elections & Offices window" width="720">

## The Rise and Fall of Dynasties

Even mighty kingdoms go through cycles of rise and decline.

A great power holds the **Mandate of Heaven**, which reflects the mood of its cities, its ruler, its vassals and the course of its wars, and affects how well its armies fight. While its rule is secure, the kingdom climbs toward its prime; as problems pile up, cities grow restless, vassals drift away, and the dynasty slides into decline.

When the capital falls or the Mandate runs out, a Great Rebellion may sweep the realm: families that resent the crown rise with their lands, cities that have lost all loyalty rise on their own, and vassals declare independence. Even after the rebellion is put down, the problems that built up over the years don't disappear overnight.

Decline is not the end, though. A dynasty that weathers the rebellion lives on with old wounds, and a new dynasty begins its own cycle afresh.

## War, Treasury and Armies

Wars end according to how they went. Once a war has gone far enough, both sides hold peace talks and settle with peace, reparations, ceded vassals or submission. Besieging armies hunt down defenders and can storm a city outright when they vastly outnumber them. On the map, borders are drawn as smooth curves, and front lines appear between warring kingdoms.

Military power now rests on finances. City governors send taxes to the national treasury, while each city pays for its local troops from its own funds. **Administrative efficiency** decides how well the government's orders reach the provinces: when it is low, taxes leak away on the way up, and arms and public works cost more. Soldiers from the capital and those sent up by other cities form the **central guard**, paid by the treasury and commanded by the kingdom; in peacetime part of it guards the capital while the rest takes turns patrolling the frontier. Local armies hold the borders.

Buildings matter now: markets make cities richer, temples keep them loyal, and barracks let them field more troops. With money to spare, the kingdom funds **public works** in its cities, and parliament decides whether spare funds lean toward public works or the Guard's arms.

War costs money. Unpaid armies fight worse; the longer the pay is owed, the more the troops lose heart and desert, and the Guard may even mutiny. The kingdom's treasury ledger shows where the money comes from and where it goes.

<img src="docs/images/treasury.png" alt="Treasury page" width="720">

## Step In Yourself

Besides watching kingdoms develop on their own, you can box-select armies and right-click to order them to attack enemy cities, garrison your own or friendly cities, or camp in the field. Boats are arranged automatically for crossings by sea.

The mod also adds a set of powers: make one kingdom a vassal of another, split a city off as a vassal, incite a vassal to independence, push a dynasty through its cycle, or start a Great Rebellion yourself. You can also send a kingdom's entire army against a city, transfer cities, or annex kingdoms.

## Settings and Compatibility

Everything is in the **Diplomacy Overhaul** tab at the bottom of the screen. Each module can be turned on or off separately, and values can be tuned in the settings.

- **Existing saves**: the mod's data is stored in vanilla saves, so it works with existing worlds.
- **Mobile**: works on mobile platforms that NeoModLoader runs on.
- **Performance**: removes redundant calculations in vanilla for about 20% higher frame rate on large maps, with identical results. Also available as a standalone mod, [Performance Overhaul](https://steamcommunity.com/sharedfiles/filedetails/?id=3842906169), for players without Diplomacy Overhaul.
- **Error protection**: when a patch throws an exception, it is isolated and the affected module is switched off, so errors can't bring the game down.

## Player Guide

The [player guide](docs/en/README.md) explains how each system plays and its key numbers. Jump straight to a chapter:

| Guide | Contents |
|---|---|
| [Governments and Rulers](docs/en/government.md) | Monarchy and republic, titles, consul elections, changes of government, crowning an emperor, seizing power |
| [Parliament and Policies](docs/en/parliament.md) | How clans get seats, the four factions, the effect of every policy, how bills are proposed and voted on |
| [Parliament Blocs](docs/en/blocs.md) | How blocs form and break up, how they vote, the Win Over plot, the bloc layer and list |
| [Rise and Fall of Dynasties](docs/en/cycle.md) | Mandate of Heaven, the four phases from Renewal to Collapse, Restoration, Great Rebellion |
| [Vassals](docs/en/vassals.md) | Where vassals come from, Integration and provinces, why vassals break away |
| [War and Peace Talks](docs/en/war.md) | When kingdoms go to war, war score, treaties, sieges |
| [Commanding Armies](docs/en/commands.md) | Giving orders to armies as the player: attack, garrison, camp |
| [Guard and Local Armies](docs/en/armies.md) | How a kingdom deploys its armies, the split between Guard and local armies, armament |
| [Treasury, Pay and Public Works](docs/en/treasury.md) | Where money comes from, where it goes, what happens when pay is missed, what buildings do and public works |
| [Plots](docs/en/plots.md) | The plots added by the mod and when kings start them |
| [Powers and Settings](docs/en/powers.md) | Every power and setting in the tab |
| [FAQ](docs/en/faq.md) | "Why did this happen?" |

## Manual Installation

If you don't use the Workshop:

1. Install [NeoModLoader](https://github.com/WorldBoxOpenMods/ModLoader)
2. Download the latest `DiplomacyOverhaul-v*.zip` from [Releases](https://github.com/Lapis0x0/worldbox-diplomacy-overhaul/releases)
3. Extract it into the `Mods` folder in the game directory so that you get `Mods/DiplomacyOverhaul/mod.json`. On Steam, find the game directory by right-clicking WorldBox in your library → Manage → Browse local files
4. Launch the game; NML compiles and loads the mod

To update, delete the old `DiplomacyOverhaul` folder before extracting the new one. If you already subscribe on the Workshop, don't install manually as well; the two copies conflict.

## Development

Full rules, implementation notes and the local development workflow are in the [developer docs](docs/dev/README.md) (Chinese).

## License

MIT, see [LICENSE](LICENSE).
