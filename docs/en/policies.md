# Policies and Regimes

Parliament shapes a kingdom through three categories of policy: **Domestic**, **Military**, and **Foreign**. Options within each policy lie along a political axis from conservative or decentralist on one end to reformist or centralist on the other. Together, active policies determine the realm's **regime name** and directly affect provincial city loyalty.

*Vassal Policy* and *Vassal Tribute* appear only for overlords; *Fealty* appears only for vassals.

## Domestic Policies

### Government

Switches between **Monarchy** and **Republic**, requiring a **three-quarters** supermajority. Adopting a republic steps down the monarch and triggers a consul election; adopting a monarchy makes the incumbent consul's clan the new royal house.

### Appointments

Determines who fills vacant city lordships, reshaping parliament's clan composition over time.

| Option | Appointee | Admin. Efficiency | Political Effect |
|---|---|---|---|
| Hereditary Office | Member of the previous lord's clan | −5 | Provincial clans keep their cities and seats |
| Royal Kin First | Royal family preferred (*Seniority* in republics) | −5 | Expands Royal Kin representation |
| Meritocracy | Most capable candidate nationwide, regardless of birth | +5 | Continuously creates new clans |

### Land Grants

Governs how readily the realm grants rebellious, conquered, or outlying cities as vassals.

| Option | Effect | Admin. Efficiency |
|---|---|---|
| Feudalism | Frequently grants rebellious and conquered cities as vassals; favors royal appanages | −5 |
| Limited Grants | Grants cities only when exceeding the city limit | 0 |
| Direct Rule | Rarely grants vassals; actively brings provinces under direct rule | +5 |

### Taxation

Sets the share of income city lords remit to the state each year; see [Treasury, Administration and Works](treasury.md#tax-flows).

| Option | Share Sent to State |
|---|---|
| Tax Farming | 25% |
| Shared Revenue | 50% |
| Central Collection | 75% |

Elves start on *Tax Farming*, sheep start on *Central Collection*, and all other species start on *Shared Revenue*. This policy replaces vanilla's *Low Tribute* and *High Tribute* traits.

### Fiscal Priority

Sets spending caps on [standard armament](military.md#standard-armament) and [public works](treasury.md#public-works) using treasury funds above the [military reserve](treasury.md#expenditures-and-reserves). Both draw only as needed; unspent gold remains in the treasury.

| Option | Allocation |
|---|---|
| Public Works Only | All surplus goes to public works; the Guard forges its own gear as in vanilla |
| Public Works First | Most surplus goes to public works; replaces missing Guard gear without upgrading tiers |
| Balanced Funding | Splits surplus evenly; upgrades Guard material tier once 90% of strength is equipped |
| Armament Only | All surplus goes to equipping and upgrading the Guard |

### Cultural Policy

Sets how the realm treats residents of different cultures, languages, and religions.

| Option | Effect |
|---|---|
| Local Customs | Halves loyalty penalties in cities differing from the capital in culture, language, or religion |
| Natural Course | Standard vanilla behavior |
| Uniformity | Increases those loyalty penalties, but converts a portion of residents each year; assimilation accelerates as more of the city is converted |

### Migration

Decides whether the realm pays households to resettle in another of its cities. Requires at least two cities.

| Option | Effect |
|---|---|
| Rebuild the Provinces | Each year, moves residents from the most crowded cities to the single city, other than the capital, most in need of people, helping war-torn cities recover |
| Free Movement | Standard vanilla behavior |
| Grow the Capital | Moves residents from the most crowded cities to the capital |

Migrants are civilians who can still have children, together with their underage children. At most 10 people move per year across the realm, and the treasury pays a resettlement cost for each (5 gold base). Residents only move between cities connected by land. A city stops receiving settlers once its population fills its housing, so no one moves while every city is full.

## Military Policies

### Army

Sets the share of each non-capital city's soldier cap drafted into the central [Guard](military.md#the-guard-and-state-deployment); the remainder forms local armies. Capital troops always serve in the Guard. When a city rebels, its local army joins the revolt while the Guard stays loyal to the realm: a larger Guard share means weaker rebels but a heavier burden on the treasury.

| Option | City Troops Drafted to Guard | Notes |
|---|---|---|
| Noble Retinues | 0% | Local armies attack offensively as in vanilla |
| Limited Obligation | 25% | Local armies shift to defensive border duty |
| Balanced Levy | 50% | Balanced central and local forces |
| Central Legions | 75% | Military power heavily concentrated in the Guard |

### Military Training

Sets how much the realm spends each year on training the Guard. Funds come only from money above the military reserve; when that falls short, training shrinks in proportion. Each level raises a soldier's health and damage by 5%, and training can bring the Guard up to level 10. The army window rates each army's *Army Quality* by average level: Poorly Trained, Drilled, Well-Trained, Battle-Hardened, or Veteran Elite.

| Option | Yearly Funds per 100 Guards | Yearly Experience per Guard |
|---|---|---|
| No Training | 0 | 0 |
| Routine Drill (default) | 5 gold | 10 |
| Regular Exercises | 12.5 gold | 25 |
| Professional Army | 25 gold | 50 |

### Naval Doctrine

Trades land combat damage for maritime transport capacity. Transports carry cannons to bombard coasts and ferry armies across water.

| Option | Transports per Port | Land Unit Damage |
|---|---|---|
| Land Power | 1 | +15% |
| Balanced Forces | 2 | Unchanged |
| Sea Power | 4 | −15% |

## Foreign Policies

### Foreign Policy

Modifies the baseline [diplomatic tendencies](government.md#diplomatic-tendencies) of the realm's government.

| Option | Effect |
|---|---|
| Pacifism | Doubles minimum war interval; targets only much weaker foes |
| Realpolitik | Follows baseline government tendency |
| Expansionism | Halves minimum war interval; willing to challenge slightly stronger foes |

### Vassal Policy

The overlord's unified policy toward all its vassals.

| Option | Effect |
|---|---|
| Charter of Autonomy | Vassal opinion +15; Integration −1 per year |
| Feudal Contract | Standard baseline |
| Forced Assimilation | Gradually assimilates vassal residents whose culture or religion differs from the overlord (slower than *Uniformity*, faster as conversion progresses); −30 opinion from culturally or religiously different vassals |

### Vassal Tribute

Sets the share of vassal treasury income paid to the overlord.

| Option | Paid to Overlord | Vassal Opinion |
|---|---|---|
| Let Them Recover | 0% | +20 |
| Customary Tribute | 25% | 0 |
| Heavier Tribute | 50% | −60 |
| Bleed Them Dry | 75% | −100 |

### Fealty

A vassal's own political stance toward its overlord.

| Option | Effect |
|---|---|
| Seek Autonomy | Integration −1 per year; stronger motive to plot independence |
| Honor the Contract | Standard baseline |
| Loyal Subject | Integration +1 per year; weaker motive to plot independence |

## Regime Names

Beside the kingdom name at the top of the parliament window sits the realm's **regime name**, derived automatically from its combination of active policies (hover to inspect the qualifying policies). Examples include *Feudal Fragmentation* (*Hereditary Office*, *Feudalism*, *Tax Farming*, *Noble Retinues*) and *Absolute Monarchy* (*Direct Rule*, *Central Collection*, *Uniformity*).

Parliament and ruler titles also adapt to the regime—such as *Estates General*, *Privy Council*, *Senate*, or *Grand Assembly*, and *Khan*, *Archon*, or *First Senator*.

## Local Dissent

Active policies directly affect the loyalty of cities held by provincial clans (excluding the capital and royal cities), visible in each city's loyalty breakdown:

- **Aligned / Opposed Policies**: Policies matching a clan's preferences raise loyalty; wider divergence imposes steeper penalties. Enacting unpopular policies triggers widespread provincial discontent.
- **Curbed Privileges**: Centralizing *Taxation* and *Army* beyond what a clan accepts incurs an additional loyalty penalty. Pushing both to maximum centralization frequently sparks rebellions.

Falling city loyalty feeds back into the [Dynastic Cycle](cycle.md), accelerating Mandate loss.
