# Diplomacy Overhaul Player Guide

Diplomacy Overhaul introduces internal politics, vassalage, dynastic cycles, and state finances to WorldBox. Great powers grant lands to vassals and press weak neighbors into submission; realms maintain governments and parliaments where clans form blocs, vote on policy, and contend in political situations; dynasties rise and fall through the Mandate of Heaven; wars conclude with negotiated treaties; and treasuries sustain central guards and public works. You may observe these systems unfold on their own, command armies directly, or intervene with god powers.

## Changes After Installation

- **Smooth Borders & Front Lines**: Borders on the city, kingdom, and other map layers become smooth curves following the terrain, stopping at coastlines rather than covering water. Borders between warring kingdoms are drawn in red, siege fronts advance from the attacker's side, and captured tiles flip over to their new owner's color.
- **Map Labels**: On the kingdom and alliance layers, realm names are drawn directly across their territory in proportion to their size, replacing capital banners. Zoomed out, provinces merge into their overlord and members into their alliance; zoomed in, they are labeled separately.
- **Government Titles & Subtitles**: Realm names carry their government title (such as *Duchy of Coimbra* or *Empire of Castile*). Kingdom window subtitles display the government, appending the overlord's name for vassals or the dynastic phase for great powers (such as *Empire · Prime*).
- **New Kingdom Traits**: Government, Dynastic Cycle (*Renewal*, *Prime*, *Decline*, *Collapse*), and vassal Integration (*Resentful*, *Estranged*, *Settled*, *United*). Hover over any trait for exact values and breakdowns.
- **New Kingdom Window Tabs**: *State Affairs* (Parliament and Reforms), *Elections & Offices* and *Situations* are added on the left, with *Treasury* placed above the *Interesting People* tab. Selecting a kingdom also reveals quick-access *State Affairs* and *Situations* buttons in the bottom-right corner.
- **Expanded Breakdowns & World Log**: Opinion and loyalty breakdowns include modifiers such as *Loyal to overlord*, *Overlord's fortunes*, *Opposed policies*, and *Curbed privileges*. The world log records submissions, land grants, restorations, Great Rebellions, regime changes, coronations, and peace treaties.
- **Bottom Powers Tab**: A new **Diplomacy Overhaul** tab houses all mod powers and the settings panel.

Existing saves remain compatible; missing mod data is initialized automatically upon loading.

## Chapter Directory

### Politics & Government

| Guide | Contents |
|---|---|
| [Governments and Rulers](government.md) | Monarchy and republic, titles and diplomatic tendencies, succession, consul elections, Elections & Offices window |
| [Parliament and Blocs](parliament.md) | Seats and royal kin, stances and factions, clan relations, parliamentary blocs, bills and voting, player intervention |
| [Policies and Regimes](policies.md) | Domestic, military, and foreign policies reference, regime names, local dissent, and charters |
| [Reforms](reform.md) | Four-domain reforms, city-by-city rollout and resistance, cutting decay, player controls, and unlocked policy tiers |

### Cycles & Situations

| Guide | Contents |
|---|---|
| [Dynastic Cycle](cycle.md) | Mandate of Heaven and decay, the four phases, Restoration, Great Rebellion, and weak overlords |
| [Political Situations](situations.md) | Situation mechanics and window, overlord intervention, and the five political crises |

### Diplomacy & War

| Guide | Contents |
|---|---|
| [Overlords and Vassals](vassals.md) | Camps and joint wars, how vassals are created, Integration and provinces, direct rule, opinion, and independence |
| [War and Peace Talks](war.md) | War declarations, war score, peace talks and treaty tiers, aftermath, wars of independence, and sieges |

### Treasury & Military

| Guide | Contents |
|---|---|
| [Treasury, Administration and Works](treasury.md) | Tax flows, administrative efficiency, pay and arrears, reserves, building effects, public works, and the Treasury page |
| [Guard, Local Armies and Command](military.md) | Guard and local armies, state deployment, standard armament, player orders, sea transport, and reinforcement |

### Tools & Reference

| Guide | Contents |
|---|---|
| [Powers, Plots and Settings](powers.md) | All god powers, mod plots and motives reference, and the settings panel |
| [FAQ](faq.md) | Explanations for common in-game phenomena and save compatibility |

## How the Systems Connect

- **The Dynastic Cycle** governs vassal Integration, city loyalty, and rebellion risk. A republic at its Prime may enter *Talk of Empire*, a realm in Collapse risks a *Mutiny Crisis*, and an extinct royal line triggers a *Vacant Throne*—each resolved as a political situation in parliament.
- **Vassals** arise from war surrender, land grants, and demanded tribute. Overlords and vassals fight together; when an overlord declines, vassals drift away and often break free during a Great Rebellion.
- **Wars** conclude through peace talks, awarding white peace, reparations, ceded vassals, or submission based on war score.
- **Parliament** determines taxation, army organization, land grants, and foreign policy. Clans form blocs to vote together; bitter rivalry between two dominant blocs plunges the realm into *Factional Strife*, dragging down administrative efficiency and risking dissolution, civil war, or a coup.
- **The Treasury** collects city taxes and vassal tribute to fund Guard pay, standard armament, public works, plots, and war reparations.

For exact formulas and implementation details, see the [developer docs](../dev/README.md) (in Chinese).
