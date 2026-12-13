# Powers and Settings

All the powers are in the "Diplomacy Overhaul" tab at the bottom, in four groups from left to right: Settings, Vassals, War, and City Management. For powers that take two clicks, an arrow is drawn on the map after the first click, and clicking the first target again cancels the power.

## Vassals

| Power | How to use | Effect |
|---|---|---|
| Make Vassal | Click the overlord, then the vassal | The second becomes a vassal of the first |
| Incite Independence | Click a vassal | It immediately starts a war of independence against its overlord |
| Great Rebellion | Click a kingdom | A Great Rebellion breaks out at once |
| Mandate of Heaven | Click a large kingdom | Advances the dynastic cycle one phase; using it again in Decline starts a Great Rebellion |
| Release as Vassal | Click a non-capital city | It becomes a kingdom and a vassal of its former kingdom |

For the rules, see [Vassals](vassals.md) and [Rise and Fall of Dynasties](cycle.md).

## War

| Power | How to use | Effect |
|---|---|---|
| Command Army | Click an army, then the target | A foreign city is attacked, a friendly city is garrisoned, open ground becomes a camp, and clicking the post cancels the order |
| Kingdom Offensive | Click the kingdom sending troops, then the target city | All its armies attack a foreign city, or all go to garrison a friendly city |
| Hand Back Command | Click a kingdom | All its armies that follow the player's orders are handed back to the AI |

Without holding a power, armies can also be box-selected and given orders with the right mouse button; see [Commanding Armies](commands.md).

## City Management

| Power | How to use | Effect |
|---|---|---|
| Transfer City | Click a city, then the receiving kingdom | The city goes to the receiver; a capital cannot be transferred |
| Annex Kingdom | Click the annexing kingdom, then the kingdom to be annexed | All cities and vassals of the annexed kingdom go to the annexer; if the annexer is itself a vassal, those vassals are freed |

## Settings

Open them with the settings button at the far left of the tab. The left column has four sections: Diplomacy, Domestic, Military & Economy, and Display & Performance. Each page is one system: the main switch and its sub-switches at the top, and adjustable values below; click a group title to expand it. Switches take effect immediately; values can be changed with the buttons on either side or typed in. Changed values turn gold, and "Reset" restores that row; the buttons at the bottom reset the page or everything.

| Page | Can be turned off | Adjustable values |
|---|---|---|
| Vassals | Grants and submission, plus granting rebel cities, granting conquests, royal appanage, demanding tribute, vassal independence, and provinces | Province threshold, vassal city cap, conquest grant chance, tribute power ratio, minimum chance a vassal joins a war |
| Peace Talks | Peace talks (when off, the vanilla peace negotiation returns), plus the cede-vassals and submission treaties | Minimum war length, war score needed for each treaty, reparations rate |
| Parliament & Policies | Parliament and policies (when off, policies have no effect and tribute follows the vanilla traits), plus parliaments proposing bills, policy affecting loyalty, assimilation, and blocs | Session interval, vote needed to change the government, tax and vassal tribute rates, share of troops drafted into the Guard |
| Dynastic Cycle | Dynastic cycle, plus Mandate affecting damage and the three parts of a Great Rebellion: clans rising, cities rising, vassals revolting | Cities needed to enter the cycle, Mandate thresholds for Prime, Decline and the Great Rebellion, Mandate from winning or losing wars and losing the capital |
| Government | Government follows power, new republics, republic on extinction, coups in chaos, inheriting the throne | Consul's term, yearly coup chance |
| Situations | Mutiny crisis, power behind the throne, talk of empire, vacant throne, factional strife | How long each situation runs |
| Army | Military overhaul (when off, armies behave as in vanilla and the army command powers are removed), plus armory, box select orders, and sea transport | Guard company size, retreat threshold, overwhelming siege ratio, weapon damage bonus by material |
| Treasury & Works | Building effects, public works, unpaid troops | Soldier pay, king's share, treasury reserve, market, temple and barracks effects, works limits |
| Display | Government and titles (realm names show their government, past rulers show titles), policy notices, smooth borders (with siege fronts, war fronts, province borders and flips on capture; small unclaimed pockets of mountain or lakeshore inside a realm are drawn as part of it; when off, the square borders return), map labels (when off, the capital banners return) | Border curvature (0 for square borders), label split point (0 keeps provinces and members always labeled separately) |
| Performance | Optimize base game (does not change outcomes; about 20% more frames on large maps), plus throttled redraws and the event feed limit | — |

All switches are on by default, and the default values are the ones given throughout this guide.
