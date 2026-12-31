# Treasury, Administration and Works

Every kingdom maintains a dedicated **treasury** that gathers city taxes and vassal tribute to pay for the central Guard, standard armament, public works, plots, and war reparations. Cities rely on their own stockpiles to fund local armies and ordinary construction. **Administrative efficiency** underpins the entire fiscal system, determining how effectively state orders and tax collection reach the provinces.

## Tax Flows

- **Residents to City Lord**: Follows vanilla behavior—residents pay a share of their income to their city lord.
- **City Lord to Treasury**: City lords remit taxes according to parliament's [Taxation](policies.md#taxation) policy (*Tax Farming* 25%, *Shared Revenue* 50%, *Central Collection* 75%), subject to collection losses when [administrative efficiency](#administrative-efficiency) is low. Of collected taxes, 20% goes to the monarch personally (or the Protector in a Military Republic) and the rest enters the treasury; consuls in ordinary and Merchant Republics take no personal share. Half of what city lords retain enters the city stockpile. Taxes are remitted annually in the kingdom's accounting month, immediately before troop pay.
- **Vassal to Overlord**: Vassal treasury income is remitted to the overlord according to [Vassal Tribute](policies.md#vassal-tribute).

The treasury stores gold only; wood, stone, and food remain in city stockpiles. With a kingdom selected, the gold slot in the bottom info bar displays the treasury balance, mirrored beneath the ruler's personal wealth in the kingdom window and tooltip.

## Administrative Efficiency

Administrative efficiency measures how effectively central directives reach provincial cities on a 0–100 scale (50 is the neutral baseline). Two domestic policies set its base value, while stage effects during [Factional Strife](situations.md#factional-strife) further modify it:

| Policy | Lowers | Baseline | Raises |
|---|---|---|---|
| [Appointments](policies.md#appointments) | Hereditary Office −5, Royal Kin First −5 | — | Meritocracy +5 |
| [Land Grants](policies.md#land-grants) | Feudalism −5 | Limited Grants | Direct Rule +5 |

| Range | Tier |
|---|---|
| 0–19 | Paralyzed |
| 20–39 | Lax |
| 40–59 | Steady |
| 60–79 | Orderly |
| 80–100 | Efficient |

- **Below 50**: Causes tax collection losses (roughly 20% lost at 40 efficiency, up to 90% at 0) and inflates treasury costs for armament and public works (up to 1.6× at 0).
- **Above 50**: Raises the direct city limit by 1 per 8 points (up to +6), reducing involuntary land grants and encouraging direct rule; reduces armament and public works costs (down to 0.8× at 100).
- **Mandate**: Contributes directly to [Dynastic Cycle](cycle.md#governance-factors) governance, slowing dynastic decay.

The current tier is displayed above the treasury row in the kingdom window and tooltip; hover over it in the kingdom window for sources, exact score, and active modifiers.

## Pay and Arrears

Cities pay local troops from city stockpiles, while the treasury pays the [Guard](military.md#the-guard-and-state-deployment) at a base rate of 0.5 gold per soldier per year.

- **Fiscal Discipline**: Cities recruit local troops only when stockpiles cover one year of local pay; the size of the Guard follows the average net income of recent years, with some extra room when the treasury is full. In peacetime, a Guard larger than the state can afford is reduced each year, with discharged soldiers returning to civilian life; no cuts are made during war. Under *Central Collection*, cities keep little gold, curbing local armies and concentrating wealth and troops at the center.
- **Declining Restraint**: During dynastic Decline, lower Mandate erodes fiscal caution, letting the Guard outgrow what the state can afford until it falls into arrears.
- **Arrears**: Any annual shortfall accumulates as arrears owed alongside the next year's pay. Recruitment halts while in arrears; the longer pay goes unmet, the more soldiers desert each year, the weaker remaining troops fight, and the higher the risk of a Guard [Mutiny Crisis](situations.md#mutiny-crisis).
- **Back Pay**: Clearing all arrears immediately restores troop morale and combat strength.

Arrears are displayed in city windows for local troops and in kingdom windows for the Guard.

## Expenditures and Reserves

| Source | Uses |
|---|---|
| City Stockpile | House construction and upgrades (vanilla), local troop pay and [standard armament](military.md#standard-armament) |
| Treasury | Guard pay, [training](policies.md#military-training) and armament, public works, [resettlement](policies.md#migration), ruler plots, war reparations |
| Ruler's Wealth | Personal equipment (vanilla) |

- **Military Reserve**: The treasury maintains a baseline reserve equal to two years of pay for a full-strength Guard (while under strength, funds prioritize reinforcement). The reserve doubles during war; in peacetime, bordering a non-camp neighbor exceeding 1.5× own strength raises the reserve by 50% (non-stacking with wartime). Armament and public works draw only from funds above this reserve, capped by [Fiscal Priority](policies.md#fiscal-priority).
- **Plots & Reparations**: A ruler can only start a plot when the treasury can cover its cost; war reparations draw an equal percentage from the loser's treasury and all city stockpiles into the victor's treasury.

## Building Effects

With *Building effects* enabled in settings, six vanilla buildings gain strategic utility. Multiple copies stack with diminishing returns (each additional building grants half the bonus of the previous one):

| Building | Effect |
|---|---|
| Market | Raises resident income, increasing city tax revenue |
| Temple | Boosts city loyalty; accelerates assimilation under *Uniformity* |
| Barracks | Increases the city's supportable army cap |
| Watchtower | Fires more arrows per volley as national armament tier rises |
| Statue | In the capital, increases the ruler's renown each year |
| Windmill | Every windmill allows nearby farmland (vanilla recognizes only the first) |

## Public Works

Through **Public Works**, the treasury directly finances extra buildings in cities: the state pays the cost, grants the city an additional building slot, and immediately selects a site to construct (if no space is available, nothing is spent). Each city can receive at most two state-funded buildings per type, with total capacity scaling by city size.

Realms prioritize pressing needs—markets in high-tax cities, temples in disloyal cities, watchtowers along active fronts or strong neighbors, barracks during war or threat, windmills in food-short cities, and statues in the capital when prosperous. If funds are temporarily short, the treasury saves toward the chosen project.

Funding public works in a non-capital city grants 10 favor from that city's clan toward the ruling clan (when parliament is enabled). State-funded structures appear in the *State-Commissioned* row of the city window.

## Treasury Page

Located in the kingdom window's left tab bar, immediately above *Interesting People*:

- **Gold**: Current treasury balance and previous year's net surplus.
- **Flow Chart**: A Sankey diagram tracing last year's inflows (top-paying cities, remaining cities, vassal tribute, reparations), central distribution (ruler's share, treasury net, efficiency loss), and outflows (Guard pay, armament, public works, plots, tribute paid, reparations paid). Band width scales with volume.
- **Ledger**: Chronological record of major fiscal events—reparations, plots, Guard arrears and back pay, tax changes, vassal shifts, and public works.

Accounts close annually; new worlds or newly enabled saves populate last year's flows after the first year-end settlement.

## Settings

On the **Treasury & Works** settings page, you can toggle *Building effects* (which also disables public works when off), *Public Works*, and *Unpaid Troops*, and tune soldier pay, ruler share, reserve years, building bonuses, and works caps.
