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

Great powers no longer have to rule everything themselves. They grant hard-to-govern frontiers and cities retaken from rebels to vassals, and send envoys to demand that weak neighbors submit. Overlords and vassals fight side by side, expanding together or holding off enemies; when unrest breaks out in a vassal, the overlord sends troops to help.

Vassal ties don't stay fixed. A fief that has been loyal for long may grow into a province of its overlord and finally come under direct rule, while a vassal that drifts away will quietly plot for independence.

## Kingdoms Have Politics

Every kingdom has its own parliament. Families win seats from the cities they hold and vote by their stances on domestic, military and foreign policy, shaping the kingdom's actual **regime**. Families court one another and form **blocs**; when the two largest blocs become bitter enemies, parliament falls into **factional strife**, government stalls, and at worst it ends in a dissolved parliament, civil war or a coup.

<img src="docs/images/parliament.png" alt="Parliament window" width="720">

Governments change with the times, too. Monarchies and republics each have their own ways of succession and election, and changes of dynasty often play out as **situations** fought over in parliament for years: an empty throne after the royal line dies out, a minister seizing power under a weak new monarch, talk of a crown in a republic at its prime, or generals pressing the court in chaotic times or over unpaid wages. The families take sides by stance and interest, and together decide how it ends.

<img src="docs/images/election.png" alt="Elections & Offices window" width="720">

## The Rise and Fall of Dynasties

Even mighty kingdoms can't escape the cycle of rise and decline.

A great power holds the **Mandate of Heaven**, which rises and falls with the mood of its cities, the deeds of its ruler, the loyalty of its vassals and the course of its wars, and directly affects how well its armies fight. While its rule is secure, the kingdom reaches its prime; as problems pile up, unrest spreads, vassals drift away, and the dynasty slides step by step into decline.

When the capital falls or the Mandate runs out, a Great Rebellion may sweep the realm: families with long-held grudges rise up, cities that have lost all loyalty revolt on their own, and vassals break away. Even if the rebellion is put down, years of accumulated ills don't vanish overnight.

## War, Treasury and Armies

Wars end according to how they went. Once a war has gone far enough, both sides sit down to talk peace, settling with peace, reparations, ceded vassals or submission. Besieging armies hunt down defenders and storm a city outright when they vastly outnumber them. We also redrew the borders on the map: smooth borders follow mountains and coastlines, and front lines shift as wars go back and forth.

Military power rests on finances. Taxes from across the realm flow into the treasury to pay for the **central guard** under the kingdom's command, while local troops are kept by each city. **Administrative efficiency** decides how far orders and taxes actually reach; when the treasury has money to spare, parliament decides whether it goes to **public works** in the cities or to arming the Guard.

War costs money. Once the treasury runs dry and pay falls behind, armies fight worse; the longer it drags on, the more the troops lose heart, and the Guard may even mutiny.

<img src="docs/images/treasury.png" alt="Treasury page" width="720">

## Step In Yourself

Besides watching the world run on its own, you can box-select armies and right-click to order them to attack, garrison or camp in the field, with boats arranged automatically for crossings by sea. The mod also adds a set of powers to reshape vassal ties, steer a dynasty's rise and fall, or command armies and redraw territory.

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
