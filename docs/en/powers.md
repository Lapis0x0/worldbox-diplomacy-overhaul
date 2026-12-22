# Powers, Plots and Settings

All mod powers and settings reside in the **Diplomacy Overhaul** tab on the bottom toolbar, organized from left to right into **Settings**, **Vassals**, **War**, and **Territory**. Two-step powers draw an arrow from the first selected target; clicking the first target again cancels the selection.

**Command Army** and **Annex** each have two modes and **Withdraw Divine Will** has three, marked by the dots on the button's lower edge: clicking the button repeatedly cycles through the modes and then off. If you switch to another power midway, the mode is remembered for the next time you pick it.

## Vassal Powers

| Power | Usage | Effect |
|---|---|---|
| Make Vassal | Click overlord, then target kingdom | Makes the target a vassal of the overlord |
| Incite Independence | Click a vassal | Launches an immediate war of independence against its overlord |
| Great Rebellion | Click a kingdom | Triggers an immediate Great Rebellion |
| Mandate | Click a great power | Advances the Dynastic Cycle one phase (advancing from Decline triggers a Great Rebellion) |
| Release as Vassal | Click a non-capital city | Releases the city as a vassal of its former realm |
| Withdraw Divine Will | Click a city to affect its **Kingdom**, **Clan** or **Bloc**, depending on the mode | Clears the effects of dragging clans on the stance chart: they return to their natural stance and stay in or leave their bloc on their own (see [Parliament](parliament.md)) |

See [Overlords and Vassals](vassals.md) and [Dynastic Cycle](cycle.md) for detailed rules.

## War Powers

| Power | Usage | Effect |
|---|---|---|
| Command Army | **Single**: click an army, then a target. **Whole Kingdom**: click a kingdom, then a target city | Attack foreign city, garrison friendly city; a single army can also camp on open ground, or click its current post to clear |
| Release Command | Click a kingdom | Clears manual player orders on all its armies (holding the power highlights active destinations on the map) |

For quick box-select commands without switching powers, see [Guard, Local Armies and Command](military.md#player-command).

## Territory Powers

| Power | Usage | Effect |
|---|---|---|
| Annex | Click the annexer, then one target after another | City: takes the clicked city; a kingdom that loses its capital picks a new one. Kingdom: absorbs all cities and vassals of the target (if the annexer is itself a vassal, the target's vassals go free) |
| Move Capital | Click a non-capital city | Makes it the capital of its kingdom, and the ruler moves there. Every city's distance to the capital changes, which affects loyalty and how centralist its clan is |

## Mod Plots and Motives

The mod adds diplomatic and political plots governed by a **motive** system: prerequisites determine eligibility, while motive determines urgency based on circumstances and ruler traits. Ruler plot costs are paid from the treasury; plots forced via the vanilla Plot Editor bypass motive checks.

Additionally, city-lord rebellion plots abort automatically if the city stabilizes before completion (preventing transient ruler-death loyalty dips from causing unnecessary revolts; player-forced plots are unaffected).

| Plot | Initiator | Primary Motive | Favored Traits |
|---|---|---|---|
| Independence Plot | Vassal ruler | Low opinion of overlord; overlord tied up in other wars | Aggressive, Ambitious |
| Demand Tribute | Strong ruler | Large strength advantage over a neighbor | Aggressive, Diplomatic, Ambitious |
| Peace Talks | Belligerent ruler | Leader meets war score goal; loser suffers mounting losses or war fatigue | Diplomatic (loser) |
| Royal Appanage | Monarch | Direct cities exceed the city limit | Stewardship |
| Direct Rule | Overlord with provinces | Direct cities below the city limit | Stewardship |
| Win Over | Clan head | Target close to bloc threshold; clan lacks allies | Diplomatic, Ambitious |
| Merge Blocs | Bloc leader | Facing a larger shared rival bloc | Diplomatic, Ambitious |
| Leave Bloc | Non-leader clan head | Growing dissatisfaction with the bloc | Hotheaded, Ambitious |

- Content rulers rarely initiate plots; ambitious rulers favor independence and tribute demands.
- Parliament policies adjust motives: *Feudalism* encourages *Royal Appanage*, *Direct Rule* encourages annexing provinces, and *Seek Autonomy* encourages *Independence Plots*.
- *Peace Talks* replaces vanilla's peace negotiation plot.

Full conditions and outcomes are covered in [Overlords and Vassals](vassals.md), [War and Peace Talks](war.md), and [Parliament and Blocs](parliament.md).

## Settings Panel

Opened via the leftmost button in the tab. The left sidebar groups pages into **Diplomacy**, **Domestic**, **Military & Economy**, and **Display & Performance**. Each page has its master toggle in the top right. Options of one feature share a panel, and the panel's header can switch the whole feature. Toggles take effect immediately; numbers can be adjusted with buttons or typed in. Modified values highlight in gold and can be reset individually, per page, or globally.

| Section | Page | Toggles | Tunable Values |
|---|---|---|---|
| **Diplomacy** | Vassals | Grants & submission master toggle; grant rebel cities, grant conquests, royal appanage, demand tribute, vassal independence, provinces | Province threshold, vassal city cap, conquest grant chance, tribute power ratio, minimum war join chance |
| | Peace Talks | Peace talks master toggle (restores vanilla peace plot); cede vassals, submit in defeat | Minimum war length, treaty score thresholds, reparations rate |
| **Domestic** | Parliament & Policies | Master toggle; AI bill drafting, policy loyalty effects, assimilation, parliamentary blocs | Session interval, government change supermajority, tax & tribute rates, Guard draft shares |
| | Reforms | Reforms master toggle; rulers launch reforms | Time per city, reform funding |
| | Dynastic Cycle | Master toggle; Mandate army damage, clan uprisings, city revolts, vassal revolts | Cycle city threshold, phase Mandate thresholds, war & capital-loss Mandate shifts |
| | Government | Government follows power, new republics, republic on extinction, Collapse coups, inherit the throne | Consul term length, yearly Collapse coup chance |
| | Situations | Mutiny Crisis, Power Behind the Throne, Talk of Empire, Vacant Throne, Factional Strife | Base duration of each situation |
| **Military & Economy** | Army | Army Overhaul master toggle (restores vanilla armies and removes command powers); armory, box-select orders, sea transport | Guard company size, retreat threshold, overwhelming siege ratio, weapon damage bonuses |
| | Treasury & Works | Building effects, public works, unpaid troop penalties | Soldier pay, king's share, reserve years, market/temple/barracks bonuses, works caps |
| **Display & Performance** | Display | Smooth borders (siege fronts, war fronts, province borders and capture flips can be turned off separately), map labels, government & titles, policy notices | Border curvature (0 = vanilla squares), label split point (0 = always separate) |
| | Performance | Optimize base game (~20% higher FPS on large maps, identical outcomes), throttle redraws, event feed limit | — |

All toggles are enabled by default, and default numeric values match those cited throughout this guide.
