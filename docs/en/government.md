# Governments and Rulers

Every kingdom belongs to either a **monarchy** or a **republic**. Monarchies pass rule down through a royal house; republics have no royal line and elect a consul through parliament at fixed intervals. A realm's displayed government title also depends on its size and vassal status, and its ruler's title updates accordingly.

## Governments and Titles

Government appears as a kingdom trait, in the realm name, and in the kingdom window subtitle (government suffixes on realm names can be disabled in settings).

| Government | Applies To | Ruler Title |
|---|---|---|
| Kingdom | Monarchy with 5 or fewer cities | King |
| Empire | Monarchy with 6 or more cities (including vassals) | Emperor |
| Republic | Standard republic | Consul |
| Merchant Republic | Republic whose culture has *Golden Rule* | Consul |
| Military Republic | Republic established by a military coup | Protector |
| Duchy | Vassal of a monarchy | Duke |
| Dominion | Vassal of a republic | Consul |
| Province | Vassal at *United* Integration | Governor |
| Hereditary Province | Province sharing its overlord's royal clan | Prince |

Becoming a vassal alters only the displayed title; independence restores the prior government. See [Overlords and Vassals](vassals.md#provinces) for province rules. UI labels and world log entries replace "King" with the appropriate title, and republics replace the crown icon with a golden wreath. The *Past Rulers* list records each ruler's final title in office.

The titles of King, Emperor, and Consul also adapt to the realm's [regime name](policies.md#regime-names) (such as *Khan*, *Archon*, or *First Senator*); Protector and vassal titles remain fixed.

## Diplomatic Tendencies

Each government carries distinct war intervals and domestic traits. Kingdoms and Empires follow vanilla war declaration rules.

| Government | Minimum War Interval | Eligible Targets | Additional Trait |
|---|---|---|---|
| Kingdom, Empire | 5 years | No stronger than self | Empires press neighbors to submit more easily |
| Republic | 10 years | No stronger than self | City loyalty +5 |
| Merchant Republic | 15 years | Less than half own strength | City loyalty +5 |
| Military Republic | 2 years | Up to 1.25× own strength | Conquered cities are annexed directly, never granted |
| Vassal | — | — | Cannot declare war independently |

Strength comparisons count the entire camp (overlord, vassals, and allies). Parliament's [Foreign Policy](policies.md#foreign-policy) further modifies war intervals and target thresholds.

## Founding Governments

When a new kingdom is founded, its chance of becoming a republic depends on its culture:

| Culture Trait | Republic Chance |
|---|---|
| *Diplomatic Ascension*, *Golden Rule* | 50% |
| *Crown of Renown* | 25% |
| Other cultures | 10% |

After founding, a realm's form of government changes only through a parliamentary vote (requiring a three-quarters supermajority, see [Policies and Regimes](policies.md#domestic-policies)) or a [political situation](situations.md).

## Monarchical Succession and Inheritance

Monarchies follow hereditary succession. If a monarch dies with no remaining heir in the domestic royal clan, a monarch of the same royal clan ruling a vassal (such as a previously granted royal appanage) may return to **inherit the throne**, merging that vassal directly into the overlord.

If no royal heir exists in either the realm or its vassals, a multi-city monarchy enters the [Vacant Throne](situations.md#vacant-throne) situation instead of splitting apart as in vanilla.

## Republican Elections

Republics have no royal line and never fracture from dynastic extinction. Their leader is chosen by parliament:

- **Candidates**: Typically three—the incumbent consul, one nominee from each parliamentary bloc, and the most capable and renowned city lord among unaligned clans. Minors cannot stand.
- **Voting**: Bloc members cast all their seats for their bloc's nominee; unaligned clans vote for the candidate closest to their own stance. The candidate with the most votes wins, and defeated blocs record a grudge against the victor's bloc.
- **Term**: 12 years, with re-election permitted. If a consul dies in office, an immediate by-election is held.
- **Capital Advantage**: The capital's seats belong to the incumbent consul's clan, giving the sitting consul a structural advantage.

## Elections & Offices Window

Located on the third tab on the left of the kingdom window:

- **Republics**: Displays the current consul, years until the next election, projected vote counts, and each clan's voting intention (blocs are grouped and expandable). Includes **Hold Election Now** and **Appoint Consul** buttons for direct intervention.
- **Monarchies**: Displays the current monarch and the line of succession, with royal-clan vassal rulers listed after domestic royal members.
- **Fief Map**: Colors each city by its ruling clan. Hover to see the city lord and the clan's cities and seat count; click a city or a seat on the left to highlight that clan, and click again to clear it.

## Player Intervention and Settings

- **Manual Change**: Assign a government trait in the vanilla Trait Editor to switch between monarchy and republic (Kingdom vs. Empire still follows city count). Assign *Province* or *Hereditary Province* to promote a vassal, or *Duchy* / *Dominion* to revert it.
- **When Parliament Is Disabled**: Ruler titles no longer adapt to regime names; an extinct royal line bypasses *Vacant Throne* and directly converts to a republic by culture chance (80% for *Diplomatic Ascension* or *Golden Rule*, 40% otherwise, splitting as in vanilla if it fails); republican coronations and Collapse coups resolve directly without situations.
- Individual toggles are found under the **Government** and **Situations** pages in settings; see [Powers, Plots and Settings](powers.md#settings-panel).
