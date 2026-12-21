# Reforms

While policies set a realm's immediate direction through parliamentary votes, **reforms** expand what the state is capable of doing. Driven by the ruler rather than parliament, each reform costs treasury funds and time, spreading city by city from the capital across the realm.

- **Eligibility**: Only realms in the [Dynastic Cycle](cycle.md) can pursue reforms; vassals and minor realms cannot start an agenda. A realm that leaves the cycle or becomes a vassal halts its agenda and keeps its reform progress, but all reform effects are suspended until it re-enters the cycle.
- **Four Domains, Two Independent Branches**: Reforms span **Finance, Military, Provinces, and Officials**. Each domain has a **Decentralize** branch and a **Centralize** branch of three tiers each (24 levels total). Both branches accumulate independently—enacting one never dismantles the other. A change of ruler shifts only the next agenda; enacted reforms remain.
- **Unlocking Policy Extremes**: Enacting Tier III of a branch (covering at least half the realm's population) unlocks an extra extreme option on that end of the matching policy (8 new options total) for parliament to adopt.
- **Stored on Cities**: Reform progress belongs to each city. Realms founded on empty land start from scratch; rebels and breakaway states keep the reforms of the cities they take; dynasty changes leave reforms intact; conquered or annexed cities carry their reforms to their new realm.

## How Reforms Spread

- **Setting an Agenda**: A reigning ruler starts an agenda via the *Push Reform* plot (one agenda at a time), weighing their own stance, domestic resistance, and the urgency of dynastic decay to choose between decentralizing and centralizing, and favoring the domain where they stand out most among contemporary rulers (stewardship for Finance, warfare for Military, diplomacy for Provinces, intelligence for Officials). Aging realms with heavy decay push reforms more eagerly.
- **City-by-City Rollout**: Progress starts in the capital and spreads to neighboring cities once a neighbor passes 50% (reaching overseas cities by distance from the capital once land fronts stall). Capable rulers, higher administrative efficiency, loyal cities, and supportive clans all speed rollout.
- **Funding**: While an agenda is active, 20% of the year's tax receipts—but no less than 60 / 90 / 120 gold per year for Tier I / II / III—is drawn from the treasury after troop pay and logged under **Reforms** in the ledger.
- **Enactment and Renewal**:
  - **Enacted**: As soon as **50%** of the realm's population has adopted the tier, it takes effect—unlocking the next tier (or the new policy option at Tier III). The agenda continues rolling out to remaining cities until no city can advance further.
  - **Scope**: City-level effects apply only in cities that have completed the tier; realm-level effects apply in full once enacted.
  - **Cutting Decay**: Every city that completes a tier reduces dynastic [Decay](cycle.md) in proportion to its share of the realm's population (roughly a 20% reduction across a full realm), making reform a key tool for reviving a declining empire.

## Resistance, Shortfalls, and Regression

- **Resistance**: A city's stance follows its lord's clan (or the unified stance of their parliamentary bloc). Supporters accelerate progress; opponents slow it down, and strong opposition halts rollout altogether (**resistance**). Resisting cities lose −5 loyalty per year while targeted (up to −30), which can spark rebellion.
- **Treasury Shortfalls**: If the treasury cannot cover the year's reform funding, rollout pauses nationwide. After 2 consecutive years of shortfall, cities currently in progress lose 10% progress per year (completed cities are unaffected); after 5 consecutive years, the agenda is abandoned.
- **Failure**: If an agenda stalls (resistance, low loyalty or no cities left to reach) before reaching 50% coverage, it fails. Existing city progress is kept for future attempts, and the ruler will not propose that branch again for 10 years.
- **Regression**: Each year, a city with negative core loyalty loses 10% adoption in its least-established reform (the branch it has adopted least) until loyalty recovers; fully adopted higher tiers are the last to erode. If regression, rapid expansion, or secession drops coverage below 50%, the tier lapses—and any Tier III policy option reverts to the adjacent standard option.

## Interface and Player Controls

With a kingdom selected, open the **Reforms** tab on the left side of the kingdom window. The upper section displays all four domain axes and their outer policy diamonds, with golden borders showing rollout progress and safety margin above 50%. The lower section shows the selected reform's effects, projected outcome, a population grid, a city detail bar, and a realm map colored by city status. Hovering over the grid or map inspects any city's progress and stance.

Players can intervene directly using the buttons beside the selected reform:

| Action | Available When | Effect |
|---|---|---|
| **Begin** | Open | Sets the tier as the active agenda (replacing any current agenda while keeping its city progress) |
| **Decree** | Enacting | Immediately completes the tier in every city (including resisting ones), cuts decay as normal, and ends the agenda |
| **Halt** | Enacting | Ends the agenda and stops funding while keeping progress; if the reform has not yet succeeded, blocks the ruler from picking that branch for 20 years |
| **Abolish** | Outermost enacted tier | Clears that tier from all cities and steps back one tier; abolishing Tier III also revokes its policy option |

## Reforms by Domain

Outside Military, Centralize tiers also grant +1 / +1 / +2 administrative efficiency and Decentralize tiers grant −1 / −1 / −2.

### Finance (Taxation Policy)

| Branch | Tier | Name | Summary of Effects |
|---|---|---|---|
| Centralize | I | Tax Census | City income +10%, city loyalty −15 |
| Centralize | II | Unified Ledgers | Tax waste halved nationwide |
| Centralize | III | State Trade | Treasury tax income +10%, non-capital loyalty −25; unlocks **State Monopoly** (90% tribute) |
| Decentralize | I | Market Charters | City loyalty +15, city tribute −5% |
| Decentralize | II | Guild Autonomy | State building costs −15% |
| Decentralize | III | Free Towns | City loyalty +25; unlocks **Chartered Towns** (10% tribute, non-capital loyalty +25) |

### Military (Military Policy)

| Branch | Tier | Name | Summary of Effects |
|---|---|---|---|
| Centralize | I | Common Drill | Guard damage +5% |
| Centralize | II | State Armories | Treasury arms spending −15% |
| Centralize | III | Standing Garrisons | City guard troops +10%, city loyalty −15; unlocks **Mass Mobilization** (100% guard outside capital) |
| Decentralize | I | Town Militia | City local troops +15% |
| Decentralize | II | Lords' Retinues | City local troop damage +10% |
| Decentralize | III | Armed Autonomy | Local troop damage +10%, guard damage −5%; unlocks **Feudal Levy** (50% capital guard, local troop damage +10%) |

### Provinces (Territorial Policy)

| Branch | Tier | Name | Summary of Effects |
|---|---|---|---|
| Centralize | I | Surveyed Borders | Governance limit +2, vassal favor −5 |
| Centralize | II | Standing Offices | City loyalty +15 |
| Centralize | III | Royal Inspectors | Vassal integration +1/year, vassal favor −10; unlocks **Indivisible Realm** (no grants, reclaim desire doubled) |
| Decentralize | I | Local Charters | Foreign loyalty penalties halved, city stops assimilation |
| Decentralize | II | Oaths of Fealty | Vassal favor +15 |
| Decentralize | III | Concord of Realms | Vassal independence desire halved; unlocks **Perpetual Fiefs** (grant chance doubled, no reclaiming) |

### Officials (Office Policy)

| Branch | Tier | Name | Summary of Effects |
|---|---|---|---|
| Decentralize | I | Peerage Rolls | Political dissent loyalty penalty −25% |
| Decentralize | II | Hereditary Privilege | City loyalty +15 when a house keeps its lordship |
| Decentralize | III | Council of Elders | Non-ruling houses' city loyalty +25, reform speed −15%; unlocks **Aristocratic Rule** (hereditary offices, different-clan loyalty penalty halved) |
| Centralize | I | Open Examinations | Mandate lost to a weak ruler halved, decentralist houses' city loyalty −15 |
| Centralize | II | Rotation of Office | City reform speed +20%, city loyalty −15 |
| Centralize | III | Promotion by Merit | Extra +3 administrative efficiency (+5 with gradient), non-ruling houses' city loyalty −25; unlocks **Civil Service** (merit appointments, governance limit +2, non-ruling houses' city loyalty −25) |

> Reforms are enabled or disabled together with *Parliament and policies*.
