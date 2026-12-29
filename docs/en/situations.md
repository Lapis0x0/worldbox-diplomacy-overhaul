# Political Situations

While parliament handles routine policy votes, **political situations** resolve constitutional crises and power struggles that cannot be settled by an ordinary bill. Once triggered, clans, blocs, and external pressures push a situation's progress toward opposing outcomes over months or years.

## Mechanics and Window

- **Progress & Stages**: Each situation tracks progress from 0 to 100—the left end represents stability or containment, and the right end represents upheaval or triumph of the challenger. Progress spans three stages, each activating a stage effect (modifiers to city loyalty, army damage, administrative efficiency, or bill thresholds, or a stabilizing turning point); retreating out of a stage removes its effect.
- **Push & Resolution**: Clans apply push based on seats, stance, and opinion of the initiator (blocs calculate collectively), combined with external pressures, advancing yearly (monthly for *Mutiny Crisis*). When a situation concludes, opposing sides record favors and grudges and the result is logged in world history.
- **Overlord Intervention**: When a vassal enters *Vacant Throne*, *Mutiny Crisis*, or *Power Behind the Throne*, its overlord applies external push scaled by Integration. In mutinies and regencies, the overlord normally backs the vassal's ruler to keep order (unless relations are hostile); in a *Vacant Throne*, the overlord pushes the vassal toward its own form of government.
- **Interface**: With a kingdom selected, the **Situations button** sits directly above the State Affairs button in the bottom-right corner (also available as a tab on the left of the kingdom window). Hover to see where each active situation is heading and how long it will take; click to open the **Situations window**. Ongoing situations show their icon above the capital, one per kingdom (the most pressing). Every resolved situation remains recorded in the window for 50 years.
- **Situation List**: The **Situations** button to the right of the war list in the bottom bar lists every ongoing situation in the world, sorted by progress; click an entry to open that kingdom's Situations window. The button below it toggles the icons above capitals.

> When a realm enters Decline, the Situations window also tracks **Dynastic Decline** (*Fading Fortunes* in republics), displaying Mandate trends, governance factors, and stage effects; see [Dynastic Cycle](cycle.md).

## Factional Strife

Triggered when two parliamentary blocs each hold over 30% of seats and harbor mutual hostility.

- **Dynamics**: Deeper hostility drives the crisis toward breakdown, exacerbated by vast territory or dynastic decline; a Prime dynasty or a royal clan outside both blocs dampens escalation. In *Opposing Camps*, prolonged deadlock can wear both sides into compromise; *Mutual Sabotage* is hard to reverse; *Total Rupture* advances relentlessly until one side collapses or the system breaks.
- **Hostile Voting & Bloc Lock**: Bills proposed by one rival bloc face heightened opposition from the other, deepening grudges with every vote. Members of both blocs cannot leave, defect, or merge during the crisis or for 10 years afterward; clans dragged by the player are exempt.
- **Stages**: Progresses through *Opposing Camps → Mutual Sabotage → Total Rupture*, potentially impairing [administrative efficiency](treasury.md#administrative-efficiency), raising bill thresholds, or reducing city loyalty.

| Stability Restored (Left) | Breakdown (Right) |
|---|---|
| **Compromise**: Both blocs step back, each having the [reform](reform.md) it opposes most abolished (if any), and parliament resumes normal work | **Parliament Dissolved**: In monarchies or military republics where the ruling clan belongs to one rival bloc, the ruler closes parliament for 30 years and the opposition records deep resentment and may take up arms at once or later |
| **One-Party Dominance**: One bloc shrinks below a quarter of the other's seats or dissolves | **Civil War**: Otherwise, the opposition (or more hostile bloc) rises up with its cities (disabled if vanilla *Rebellions* law is off) |
| | **Military Coup**: A prominent general with strong forces seizes the moment to take power |

**While Parliament Is Dissolved**: No sessions or bills occur, blocs neither court nor lose members, and policies remain frozen; other situations continue normally. The opposition may take up arms in any year: more likely the closer its cities and troops come to the crown's, the deeper its resentment and the more warlike its leader, and more so while the crown is at war, behind on pay or in decline.

## Mutiny Crisis

Triggered under two conditions:

- **Collapse**: A realm in [Collapse](cycle.md) has a 10% yearly chance (20% with *Ascension of the Brave* culture), led by the highest-kill captain nationwide.
- **Unpaid Guard**: Prolonged [arrears](treasury.md#pay-and-arrears) in the Guard can spark unrest, led by the highest-kill Guard captain.

The captain's clan fronts the challenge (founding a new clan if unaligned) against the royal or ruling clan. Martial clans tend to support the mutineer, distant clans stay wary, and opinion of the crown shapes alignment. Larger army share, deeper arrears, and Collapse push toward outbreak, while dragging on saps momentum. *Mutiny Crisis* advances **monthly**, usually resolving within a year; the captain's death or departure immediately ends the threat.

| Crisis Contained (Left) | Mutiny Breaks Out (Right) |
|---|---|
| **Calmed**: Troops stand down and order returns (more likely with steady morale) | **Usurpation**: The captain seizes power (favored by large troop share and Collapse) |
| **Crushed**: The crown executes the captain; their clan resents the crown (favored by strong opposition) | **Deposition**: The ruler is executed and replaced—monarchies enthrone a new royal; republics hold a fresh election (favored by anti-crown grudges) |
| **Scattered**: The captain's troops disband homeward (favored by long arrears) | **Plunder for Pay**: Troops sack the capital to recover unpaid wages (favored by long arrears) |

In a **Usurpation**, personality decides the new regime: an ambitious general claims the throne and founds a new dynasty (resetting the cycle to Renewal); a non-ambitious general establishes a **Military Republic** as Protector.

## Power Behind the Throne

When a monarchy crowns a new ruler (outside founding or dynasty changes) with low Stewardship and Intelligence, an overmighty minister may seize effective control (unaffected for average rulers; roughly a 25% chance for the weakest tenth). A child ruler makes it likelier the younger they are, adding about 50 percentage points for a newborn, so realms with Ultimogeniture see it more often.

The challenger is chosen by higher renown between the largest Royal Kin branch (**Regency**) and the largest non-royal clan (**Overmighty Minister**), and must be an adult. Conservative clans defend the legitimate monarch, reformist clans back real power, martial clans lean toward the minister, and Royal Kin back the monarch against an outside minister. Ambitious royal regents press harder to usurp, while non-ambitious regents usually return power; the longer the monarch reigns, the stronger their footing becomes. Advances yearly, often spanning a decade or more.

| Personal Rule (Left) | Crown Changes Hands (Right) |
|---|---|
| **Power Returned**: The minister steps aside gracefully (favored by ruler capability) | **Usurpation**: A royal regent deposes the monarch; the royal clan remains unchanged |
| **Dismissed**: The monarch reclaims authority and expels the minister, earning their clan's grudge (favored by loyalist push) | **New Dynasty**: An outside minister takes the throne, founding a new royal dynasty |

Ends immediately if the monarch dies or the minister dies or leaves the realm.

## Talk of Empire

An independent republic of 6 or more cities (including vassals) in its [Prime](cycle.md), led by an ambitious, bloodthirsty, or evil consul (never content, honest, pacifist, or mild), may see the consul's clan push for an imperial crown.

- Conservative clans favor empire while reformist clans defend the republic. Prime momentum aids the push, while prolonged debate or leaving Prime erodes support.
- **Outcomes**: Reaching the left end (or losing re-election) preserves the republic; reaching the right crowns the consul as Emperor, converting the realm into an Empire under their clan.

## Vacant Throne

When a multi-city monarchy's royal line dies out with no royal-clan vassal able to [inherit](government.md#monarchical-succession-and-inheritance), the realm enters *Vacant Throne* rather than fracturing.

- The largest clan claims the throne while most others resist seeing a rival crowned. Parliament governs in the interim, tilting steadily toward a republic the longer the vacancy lasts.
- Without a monarch, city loyalty falls and the Dynastic Cycle suffers.
- **Outcomes**: Reaching the left end establishes a republic under an elected consul; reaching the right enthrones the claimant clan's head, founding a new dynasty.

## Settings and Fallback

- All five situations can be toggled individually and have their base durations tuned on the **Situations** settings page.
- Disabling *Parliament and policies* disables situations: extinct lines, republican coronations, and Collapse coups resolve via simplified direct rules, and unpaid Guard arrears no longer trigger mutinies.
