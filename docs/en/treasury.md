# Treasury, Pay and Public Works

The treasury is a kingdom's reserve of gold. In vanilla, money given to a city lord or king only goes in and never comes out, and finished buildings do very little. The mod gives every kingdom a treasury, makes cities pay for their own local troops, gives buildings real effects, and lets the kingdom pay for extra buildings in its cities.

## How Money Flows

- **Residents to city lord**: As in vanilla, residents give part of their income to the city lord.
- **City lord to kingdom**: City lords send up a share of their income according to parliament's [Taxation](parliament.md#domestic) policy: Tax Farming 25%, Shared Revenue 50%, Central Collection 75%. When [administrative efficiency](#administrative-efficiency) is low, part of it never arrives. Of what arrives, 20% goes to the monarch personally (the Protector in a military republic) and the rest goes into the treasury; in other republics the consul takes no share and everything goes into the treasury. Half of what the city lord keeps goes into the city stockpile. Every city lord hands in the taxes gathered over the year in the kingdom's yearly accounting month, before pay is issued.
- **Vassal to overlord**: Part of the vassal treasury's income goes to the overlord according to the overlord's [Vassal Tribute](parliament.md#diplomacy).

The treasury holds only gold; wood, stone, and food stay in the city stockpiles. With a kingdom selected, the gold slot in the bottom info bar shows the treasury balance. The line under the leader's wealth in the kingdom window and its tooltip also shows the treasury balance.

## Administrative Efficiency

Administrative efficiency measures how well the government's orders reach the provinces. It ranges from 0 to 100; 50 is the vanilla state with no modifiers. It is set by two parliament policies:

| Policy | Lowers | Neutral | Raises |
|---|---|---|---|
| [Appointments](parliament.md#domestic) | Hereditary Office −5 | Royal Kin First | Meritocracy +5 |
| [Land Grants](parliament.md#domestic) | Feudalism −5 | Limited Grants | Direct Rule +5 |

During [factional strife](parliament.md#factional-strife), the effects it draws also raise or lower administrative efficiency.

| Efficiency | Level |
|---|---|
| 0–19 | Paralyzed |
| 20–39 | Lax |
| 40–59 | Steady |
| 60–79 | Orderly |
| 80–100 | Efficient |

- **Below 50**: Part of the taxes city lords send up is lost, about a fifth at 40 and up to 90% at 0. Arms and public works paid for by the treasury cost more, up to ×1.6 at 0.
- **Above 50**: The city limit rises by one for every 8 points, up to +6, so the kingdom can rule more cities directly, grants fewer appanages and conquered cities, and takes provinces back more often. Arms and public works paid for by the treasury cost less, down to ×0.8 at 100.
- **Mandate**: Efficiency counts toward the dynastic cycle's governance, so efficient dynasties age more slowly.

The kingdom window and kingdom tooltip show the administrative efficiency level in the line above the treasury. Hovering over that line in the kingdom window shows what the level means, where the value comes from, the exact value, and its current effects.

## Paying the Troops

Local troops are paid by their city from its stockpile. The [Guard](armies.md) is paid by the treasury. Each soldier is paid 0.5 gold per year.

- **Recruiting**: A city recruits local troops only if its stockpile can pay all its local troops for a year. The treasury refills the Guard only if it can pay the whole Guard for two years. Army size therefore follows income, and the treasury always keeps a buffer. Under Central Collection, cities keep little money, their local armies are limited, and troops and gold concentrate at the center.
- **Lax discipline**: Once a dynasty declines, the lower its mandate, the less the court lives within its means. The treasury's buffer grows thinner, and any fall in income leads to unpaid troops.
- **Unpaid troops**: Pay that cannot be paid each year builds up as arrears, owed together with the next year's pay. While pay is owed, no new recruits are taken. The longer the arrears, the more soldiers desert each year, the less damage the rest deal, and the more likely the Guard is to cause a [mutiny crisis](government.md#mutiny-crisis).
- **Back pay**: Once all arrears are paid, morale recovers at once.

Unpaid local troops are shown in the city window and city tooltip. The unpaid Guard is shown in the kingdom window and kingdom tooltip.

## Where Money Goes

| Source | Uses |
|---|---|
| City stockpile | Building houses and upgrading buildings (vanilla), local troops' pay and [armament](armies.md#armament) |
| Treasury | The Guard's pay and armament, public works, plots started by the king, reparations after a lost war |
| King's personal wealth | His or her own equipment (vanilla) |

- **Reserve**: The treasury keeps a reserve of two years of pay for a full-strength Guard; while the Guard is below strength, gold goes to filling it first. The reserve is doubled during a war. Outside war, it is increased by half when the strongest neighboring kingdom of another camp that borders it has more than 1.5 times its strength. The two increases do not stack. Armament and public works spend only money beyond the reserve. The limit for each is set by parliament's [Fiscal Priority](parliament.md#domestic), and money not spent stays in the treasury.
- **Plots**: The cost of a plot started by a king is paid from the treasury.
- **Reparations**: After a lost war, the treasury and every city stockpile of the loser hand over gold at the same ratio, and it goes to the winner's treasury. See [War and Peace Talks](war.md#treaties).

## Buildings

With "Building effects" on in the settings, several vanilla buildings have real effects. Extra buildings of the same kind stack, but each addition has half the effect of the previous one.

| Building | Effect |
|---|---|
| Market | Residents earn more, so the tax sent up increases |
| Temple | City loyalty rises; under Uniformity, the city's residents assimilate faster |
| Barracks | The number of soldiers the city can support increases |
| Watchtower | The higher the kingdom's armament tier, the more arrows per volley |
| Statue | A statue in the capital raises the king's renown every year |
| Windmill | Farms can be placed around every windmill (vanilla uses only the first) |

With "Building effects" off, these buildings behave as in vanilla, and no public works are built.

## Public Works

Public works means the kingdom paying for an extra building in one of its cities: the treasury pays, the city may build one more building of that kind, and construction starts at once at a site chosen as in vanilla. If the city has no room, nothing is built and nothing is spent. Each city can get at most two extra buildings of each kind, and larger cities can take more in total.

The kingdom builds where it is needed most: markets in cities with high tax, temples in cities with low loyalty, watchtowers on the front and along a strong neighbor's border, barracks in wartime or under threat, windmills in cities short of food, and statues in the capital when funds are ample. Once a project is chosen, the kingdom saves up if it cannot pay yet.

When public works are built in a city held by a clan (the capital excepted), that clan records a favor of 10 toward the ruling clan. This is not recorded when parliament is turned off. The city window shows a "State-Commissioned" line listing the buildings the kingdom has funded there.

## Treasury Page

The treasury page is in the kingdom window's tab bar, above the Interesting People tab.

- **Gold**: The treasury's current gold, and last year's surplus.
- **Flow chart**: Where last year's gold came from and went. Sources are the top-paying cities, the other cities, vassal tribute, and reparations. The middle column shows, from top to bottom, the monarch's (or Protector's) share, the treasury, and taxes lost to low administrative efficiency. Uses are Guard pay, arms, public works, plots, tribute to an overlord, and reparations paid. The wider the band, the more gold.
- **Ledger**: The treasury's major events: reparations, plots, the Guard going unpaid and being paid again, tax policy changes, vassals joining or leaving, and public works.

The books close once a year, so a new world or a newly installed mod shows last year's flows only after the first year ends.
