# Reforms

While policies set a realm's immediate direction through parliamentary votes, **reforms** expand what the state is capable of doing. Driven by the ruler rather than parliament, each reform costs treasury funds and time, spreading city by city from the capital across the realm.

- **Eligibility**: Only realms in the [Dynastic Cycle](cycle.md) can pursue reforms; vassals and minor realms cannot start an agenda. A realm that leaves the cycle or becomes a vassal halts its agenda and keeps its reform progress, but all reform effects are suspended until it re-enters the cycle. For such realms the Reforms page is locked and lists what is needed: an independent realm must hold 6 cities or have a vassal, and a vassal must first break free of its overlord.
- **Four Domains, Two Independent Branches**: Reforms span **Finance, Military, Regions, and Officials**. Each domain has a **Decentralize** branch and a **Centralize** branch of three tiers each (24 levels total). Both branches accumulate independently—enacting one never dismantles the other. A change of ruler shifts only the next agenda; enacted reforms remain.
- **Unlocking Policy Extremes**: Enacting Tier III of a branch unlocks an extra extreme option on that end of the matching policy (8 new options total) for parliament to adopt.
- **Progress by City, Effect by Realm**: Rollout progress belongs to each city, and rebels or breakaway states keep the progress of the cities they take. Whether a reform is in force is decided for the whole realm: once enacted, it applies to every city, including newly conquered ones.

## How Reforms Spread

- **Setting an Agenda**: A reigning ruler starts an agenda via the *Push Reform* plot (one agenda at a time), weighing their own stance, domestic resistance, and the urgency of dynastic decay to choose between decentralizing and centralizing, and favoring the domain where they stand out most among contemporary rulers (stewardship for Finance, warfare for Military, diplomacy for Regions, intelligence for Officials). Aging realms with heavy decay push reforms more eagerly. A reform still opposed by a majority once subdued people are excluded cannot be put on the agenda, and rulers will not start one on their own above 40% opposition.
- **City-by-City Rollout**: Each city takes about 4, 5 or 7 years to complete Tier I, II or III, starting from the capital; once a city completes it, the reform moves on to its neighbors. Cities that cannot be reached by land (overseas or cut off) all start once the land rollout is finished. Less opposition and higher administrative efficiency speed rollout, and larger realms take longer.
- **Funding**: While an agenda is active, 20% of the year's tax receipts—but no less than 60 / 90 / 120 gold per year for Tier I / II / III—is drawn from the treasury after troop pay and logged under **Reforms** in the ledger.
- **Enactment**: When every city has completed the tier, the reform is enacted: it takes effect across the realm and unlocks the next tier (or the new policy option at Tier III). A reform has no effect while it is still rolling out.
- **Cutting Decay**: Every city that completes a tier reduces dynastic [Decay](cycle.md) in proportion to its share of the realm's population (roughly a 20% reduction across a full realm), making reform a key tool for reviving a declining empire.

## Opposition, Shortfalls, and Lapses

- **Opposition**: A city's stance follows its lord's clan (or the unified stance of their parliamentary bloc). Cities leaning clearly toward the other direction oppose the reform, and the more people oppose it, the slower it spreads. Opposing cities are still reformed, but lose −5 loyalty per year while targeted (up to −30), which can spark rebellion.
- **Subdued Opposition**: A ruler strong in the matching skill (stewardship for Finance, warfare for Military, diplomacy for Regions, intelligence for Officials) subdues part of the opposition: 10% of the population at the average of contemporary rulers, up to 30% at twice the average. Subdued people no longer count as opposed. The share is recalculated whenever the ruler changes.
- **Receding**: If a majority still opposes a reform in progress, it stops advancing and city progress falls each year, at no cost to the treasury. Once all progress is gone the reform fails, and the ruler will not propose that branch again for 10 years.
- **Treasury Shortfalls**: If the treasury cannot cover the year's reform funding, rollout pauses nationwide. After 5 consecutive years of shortfall, the agenda is abandoned; city progress is kept, and the ruler will not propose that branch again for 10 years.
- **Lapses**: Enacted reforms do not lapse when borders change. However, while a majority still opposes them once subdued people are excluded, they erode year by year and lose a tier once fully eroded; their effects last until then. Only one reform erodes at a time, starting with the highest tier, and a tier still being rolled out recedes first. Once opposition falls below half, the lost ground is recovered over time. If Tier III lapses, its policy option reverts to the adjacent standard option.

## Interface and Player Controls

With a kingdom selected, open the **State Affairs** tab on the left side of the kingdom window, then click **Reforms** on the window's right edge. The upper section displays all four domain axes and their outer policy diamonds, with card borders filling up as rollout progresses; a full border means the tier is enacted. The lower section shows the selected reform's effects, the estimated years to completion, a population grid, a city detail bar, and a realm map colored by city status. Opponents sit at the end of the grid, red if opposed and grey if subdued by the ruler (turning gold once the reform reaches them); if the red crosses the center line, opposition holds a majority, and a **Parliament** button takes you to the factions behind it. Hovering over the grid or map inspects any city's progress and stance.

Players can intervene directly using the buttons beside the selected reform:

| Action | Available When | Effect |
|---|---|---|
| **Begin** | Open and not opposed by a majority | Sets the tier as the active agenda (replacing any current agenda while keeping its city progress) |
| **Decree** | Enacting | Immediately completes the tier in every city, cuts decay as normal, and ends the agenda |
| **Halt** | Enacting | Ends the agenda and stops funding while keeping progress for a later attempt; blocks the ruler from picking that branch for 20 years |
| **Abolish** | Outermost enacted tier | Steps the realm back one tier; abolishing Tier III also revokes its policy option |

## Reforms by Domain

All effects apply across the realm once a tier is enacted. Outside Military, Centralize tiers also grant +1 / +1 / +2 administrative efficiency and Decentralize tiers grant −1 / −1 / −2.

### Finance (Taxation Policy)

| Branch | Tier | Name | Summary of Effects |
|---|---|---|---|
| Centralize | I | Tax Census | City income +10%, loyalty −15 |
| Centralize | II | Unified Ledgers | Tax waste halved nationwide |
| Centralize | III | State Trade | Treasury tax income +10%, non-capital loyalty −25; unlocks **State Monopoly** (90% tribute) |
| Decentralize | I | Market Charters | Loyalty +15, tribute −5% |
| Decentralize | II | Guild Autonomy | State building costs −15% |
| Decentralize | III | Free Towns | Loyalty +25; unlocks **Town Charters** (10% tribute, non-capital loyalty +25) |

### Military (Military Policy)

| Branch | Tier | Name | Summary of Effects |
|---|---|---|---|
| Centralize | I | Common Drill | Guard damage +5% |
| Centralize | II | State Armories | Treasury arms spending −15% |
| Centralize | III | Standing Army | Guard troops +10%, loyalty −15; unlocks **Mass Levy** (100% guard outside capital) |
| Decentralize | I | Town Militia | Local troops +15% |
| Decentralize | II | Lords' Retinues | Local troop damage +10% |
| Decentralize | III | Armed Autonomy | Local troop damage +10%, guard damage −5%; unlocks **Feudal Levy** (50% capital guard, local troop damage +10%) |

### Regions (Territorial Policy)

| Branch | Tier | Name | Summary of Effects |
|---|---|---|---|
| Centralize | I | Border Survey | City limit +2, vassal favor −5 |
| Centralize | II | Standing Offices | Cities can be founded and built up in desert, swamp and permafrost without the matching adaptation trait; city limit a further +3 |
| Centralize | III | Royal Inspectors | City limit a further +3, vassal integration +1/year, vassal favor −10; unlocks **United Realm** (no grants, reclaim desire doubled) |
| Decentralize | I | Local Charters | Foreign loyalty penalties halved, no assimilation |
| Decentralize | II | Oaths of Fealty | Vassal favor +15 |
| Decentralize | III | Shared Rule | Vassal independence desire halved; unlocks **Perpetual Fiefs** (grant chance doubled, no reclaiming) |

All three centralizing levels raise the city limit by 8 in total, but each city beyond the original limit costs 2 administrative efficiency (up to −16), so taxes and construction grow less efficient as the realm expands. If a reform lapses, its share of the limit is lost, and city loyalty drops sharply in a realm left over the limit.

### Officials (Office Policy)

| Branch | Tier | Name | Summary of Effects |
|---|---|---|---|
| Decentralize | I | Peerage Rolls | Political dissent loyalty penalty −25% |
| Decentralize | II | Birthright | City loyalty +15 when a house keeps its lordship |
| Decentralize | III | Council of Elders | Non-ruling houses' city loyalty +25, reform speed −15%; unlocks **Noble Rule** (hereditary offices, different-clan loyalty penalty halved) |
| Centralize | I | Civil Exams | Mandate lost to a weak ruler halved, decentralist houses' city loyalty −15 |
| Centralize | II | Rotation of Office | Reform speed +20%, loyalty −15 |
| Centralize | III | Merit System | Extra +3 administrative efficiency (+5 with gradient), non-ruling houses' city loyalty −25; unlocks **Civil Service** (merit appointments, city limit +2, non-ruling houses' city loyalty −25) |

> **Settings**: the *Reforms* settings page can turn the whole system off, or only *Rulers Launch Reforms* (reforms are then started by the player alone), and adjusts the time per city and reform funding. While off, all reform effects stop; progress is kept and resumes when turned back on. Turning off *Parliament & Policies* also stops reforms.
