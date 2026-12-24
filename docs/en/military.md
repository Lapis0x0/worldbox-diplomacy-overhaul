# Guard, Local Armies and Command

Diplomacy Overhaul restructures military organization into two tiers: the **Guard**, funded by the treasury and deployed centrally for campaigns and relief, and **local armies**, funded by individual cities primarily for border defense. Beyond watching states maneuver autonomously, players can box-select armies or use god powers to issue persistent orders.

## The Guard and State Deployment

All capital troops serve in the Guard; other cities contribute a share set by parliament's [Army](policies.md#army) policy, retaining the rest as local troops.

- **Allegiance**: The Guard belongs to the realm; local armies belong to their city lords. When a city is captured, rebels, or is ceded, its local army goes with it, while the Guard stays with the realm and fights on.
- **Organization**: Each city supplies Guard recruits up to its policy quota, replenished monthly. Guards left above quota after losing cities are not dismissed at once, but shrinking tax income can lead to unpaid wages and desertion. Each Guard company caps at 100 soldiers (named *Realm Guard I*, *II*, etc.); recruits first refill resting companies, then those at home, then those at the front, and a new company forms only when all are full. Depleted companies in the same city merge into one.
- **Banners & Survival**: Guard companies carry dark, gold-trimmed banners with a central gold star; local armies keep vanilla banners. Taking enemy cities cuts into their manpower and taxes; the Guard disbands when a realm loses its last city.

### Wartime Orders

Each month, the state assigns tasks to idle Guard companies until completed or interrupted:

| Task | Condition | Completion |
|---|---|---|
| **Relief** | A domestic or vassal city is besieged by superior enemy numbers | One month after attackers withdraw; converts to an offensive to retake the city if lost |
| **Offensive** | At war with no cities needing relief | Target captured, peace signed, or heavy losses force a retreat |
| **Rest** | Heavy casualties taken during an offensive or relief | Refills at the nearest domestic or friendly city to 80% departure strength or after 6 months |
| **Standby** | At war with no viable target, or below half strength in peacetime | Available for immediate assignment |

- Relief pulls the nearest companies until enemy numbers are matched; capital defense holds highest priority and can recall active offensives.
- Offensives prioritize populous, lightly defended, nearby cities (favoring enemy capitals), concentrating force on one target before splitting.
- Companies under manual player orders are excluded from state AI until released.
- During a [mutiny crisis](situations.md#mutiny-crisis), the leading general's troops march on the capital and ignore state orders until it ends.

### Peacetime Deployment

- **Capital Garrison**: One Guard company garrisons the capital (the sole company if only one exists).
- **Border Patrol**: Remaining companies above half strength rotate along borders between the realm's camp (overlord, vassals, allies) and foreign powers, weighted toward stronger neighbors and proximity to the capital, camping 6 months at each post (crossing by sea if no continental threats exist).
- **Rotation**: Every 10 years, the longest-patrolling company relieves the capital garrison. Companies below half strength return to the capital to refill.

Current tasks are shown in army tooltips and the army window.

## Local Armies

Local armies belong to city lords and are paid from city stockpiles. Under *Noble Retinues*, city lords send out their own armies (attacking the nearest enemy city at 70% cap). Under all other Army policies, they prioritize defense:

- **Home Defense**: Return immediately if their own city comes under siege.
- **Border Garrison**: Move to the nearest border city during war, advancing to captured enemy cities as new posts. Borders are counted across the whole camp (overlord, vassals, allies): realms that do not touch the enemy still march to a friendly border on the same landmass.
- **Combined Sally**: Launch an attack once combined local forces at a post, friendly realms included, match or exceed an adjacent enemy city's garrison.
- **Peacetime**: Return near their home city and resume vanilla behavior.

## Standard Armament

States equip the Guard and cities equip local troops with standardized gear (one weapon plus matching helmet, armor, and boots), advancing through **Copper → Bronze → Iron → Steel → Mythril → Adamantine**.

| Aspect | Guard | Local Troops |
|---|---|---|
| Funding | Treasury (capped by [Fiscal Priority](policies.md#fiscal-priority)) | Home city stockpile |
| Retained First | Treasury [military reserve](treasury.md#expenditures-and-reserves) | Two years of local pay plus housing funds |
| Modifiers | More traits than civilian craft | More than civilian craft, fewer than Guard |
| Materials | Bought from domestic cities; shortfalls purchased from caravans | Home city stockpile only |

- **Composition**: Roughly a quarter are archers (half for bow-favoring cultures); melee troops receive their culture's preferred weapon (sword, axe, hammer, or spear).
- **Upgrades**: After annual pay, the worst-equipped soldiers upgrade first while superior existing gear is kept and surplus stockpiled gear is reused. Once 90% of authorized strength reaches the current standard, the tier advances the next year (Mythril and Adamantine require domestic stockpiles sufficient for the entire force, as caravans do not sell them).
- **Damage Bonus**: State- or city-issued weapons grant scaling damage bonuses (+10% Copper, +50% Steel, +80% Adamantine).
- **Upkeep & Salvage**: Issuers pay to repair standard gear (negligible in peacetime); replaced gear is smelted for partial refunds, and cities salvage equipment from fallen defenders.

Kingdom and city windows display the prevailing equipment tier actually worn by troops. Under *Public Works Only*, the Guard forges gear as in vanilla.

## Player Command

Players may issue persistent orders to any army of any kingdom; troops follow orders until achieved, invalidated, or cancelled, at which point control returns to city lords (local armies) or state deployment (Guard).

### Order Types

| Target Clicked | Order | Behavior & Persistence |
|---|---|---|
| Foreign city | **Attack** | Declares war if not yet at war (vassals cannot declare war externally; attacking an overlord severs vassalage). Departs immediately without waiting to rally; clears upon capture or peace. *Saved with the world.* |
| Domestic or friendly city (overlord, vassal, ally) | **Garrison** | Marches to the city center and holds position to defend against attackers. *Saved with the world*; clears if the city is lost or ceases to be friendly. |
| Open ground | **Camp** | Holds position at the chosen field location. *Saved with the world*; clears if the terrain turns to water or mountains. |
| Current garrison or camp | **Clear Order** | Cancels manual orders and restores automatic control. |

### Issuing Orders

- **Box Select** (no god power required):
  - Zoomed out: left-click and drag across army banners (if multiple realms are inside the box, only the realm with the most armies is selected). Zoomed in: vanilla unit box-selection selects their parent armies. Clicking a single banner also selects that army.
  - **Right-click** a city or open ground to issue the order; right-clicking the shared garrison/camp of all selected armies clears their orders. Press **Esc** to deselect.
- **God Powers**: Use *Command Army* and *Hand Back Command* in the Diplomacy Overhaul tab; see [Powers, Plots and Settings](powers.md#war-powers).
- **Map Feedback**: Selecting armies draws an arrow to the cursor and tints hovered cities by action (red for Attack, green for Garrison, white for Clear). Ordered armies display color-coded headcounts on their banners and an *Order* row in tooltips and windows.

## Sea Transport and Reinforcement

- **Automatic Crossings**: When a target lies on another continent, armies automatically summon transports from nearby accessible ports (building one on site if none are idle). Realms without ports cannot cross and display a notice.
- **Remote Reinforcement**: Unlike vanilla (where captains must return home to take recruits), recruits march directly to join captains stationed in any domestic city on the same continent.

## Settings and Fallback

Disabling **Army Overhaul** on the *Army* settings page restores vanilla military behavior—removing the Guard, troop pay, standard armament, and command powers. Armory, box-select orders, sea transport, company caps, retreat thresholds, and weapon bonuses can each be toggled or tuned individually.
