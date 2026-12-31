# Parliament and Blocs

Every kingdom—monarchy or republic—maintains a parliament. Clans earn seats from the cities they govern, propose and vote on national policies according to their political stance and interests, and form blocs to act collectively in bills and elections.

The second tab on the left of the kingdom window is **State Affairs**, which holds Parliament and [Reforms](reform.md); switch between them with the tabs on the window's right edge. The bottom-right State Affairs button opens the same window when a kingdom is selected on the map; hover over it to see when the pending bill comes to a vote and its likely result, plus the progress and expected duration of the current reform.

## Seats and Royal Kin

- **Seat Allocation**: Each city grants seats to its city lord's clan in proportion to population (roughly 20 seats for a city of 100). Capital seats belong to the royal clan in monarchies, or to the incumbent consul's clan in republics.
- **Balance of Power**: In a single-city realm, the crown holds every seat. As the kingdom expands, the combined seats of provincial clans gradually outweigh the crown.
- **Royal Kin**: In monarchies, outlying cities governed by members of the royal family are counted separately as **Royal Kin**, while royal cities near the capital remain with the Crown. Royal Kin staunchly defend monarchy and never vote for a republic, yet resist centralization of taxes and troops and favor land grants. Republics have no Royal Kin.
- **Lineage**: Children inherit the clan of the transmitting parent. A branch retains clan status as long as a member has held kingship or a city lordship within three generations; after more than a century without office, the branch fades out.

## Stances and Factions

Every clan occupies a position along two political axes:

- **Conservative — Reformist**: Older clans and older, content, or honest clan heads lean Conservative; newer clans and younger or ambitious heads lean Reformist.
- **Centralist — Decentralist**: Clans close to the capital or led by paranoid heads lean Centralist; distant or independent-minded clans lean Decentralist. The effect of distance diminishes in small realms.

When leadership passes to a new head, the clan's stance shifts only partially toward the new head's traits. If a clan holds cities in multiple realms, each national branch maintains its own independent stance and relations; a branch that breaks away into a new realm carries its existing stance and grudges with it.

The **Politics** tab of the clan window charts the clan's position in parliament along with every bloc's area. Drag the clan to rewrite its stance (recorded as *Divine Will*; leadership changes and other factors still shift it afterward). Placing it inside a bloc's area joins that bloc, moving it out leaves, and placing it beside an unaligned clan forms a new bloc with them. Click any other clan on the chart to switch the window to that clan, so every clan in the realm can be adjusted from the same tab. The royal clan and the Royal Kin are separate branches and can be dragged independently. Dragging a bloc's outline changes its members without touching their stances: pull it outward and the clans it sweeps over join, push it inward and the clans it passes leave. Clans placed in a bloc this way will not leave over low opinion for 10 years. The [Withdraw Divine Will](powers.md) power clears these effects, returning clans to their natural stance and letting them stay or leave on their own.

The two axes divide parliament into four color-coded factions:

| | Centralist | Decentralist |
|---|---|---|
| **Conservative** | **Royalists** (Blue): established clans near the center | **Aristocrats** (Cyan): established provincial clans |
| **Reformist** | **Reformists** (Red): rising clans near the center | **Republicans** (Orange): rising provincial clans |

In republics, Royalists are called **Senators** and Republicans are called **Federalists**, keeping the same colors.

## Clan Relations

Clans sharing a parliament maintain directional opinion toward one another, shaped by:

- **Politics**: Similar stances improve opinion; opposing stances lower it.
- **Friendship & Marriage**: Clan heads who are best friends, or whose spouse belongs to the other clan.
- **Neighbors**: Governing adjacent cities (+10 opinion).
- **Bloc Ties**: Sharing a bloc fosters closeness (+15); belonging to rival blocs creates rivalry (−15).
- **Favors**: Voting in favor of a bill against one's own interest earns a favor from the sponsor; benefiting from a passed bill earns a favor toward the sponsor. Favors decay over roughly 10 years.
- **Grudges**: Defeating a sponsor's bill earns a grudge from the sponsor; suffering from a passed bill earns a grudge against the sponsor. Grudges decay over roughly 25 years.

Two-thirds of favors and grudges carry over across leadership changes. The royal clan tracks favors and grudges identically; relentless centralization steadily alienates provincial clans. The clan window's *Overview* lists friendly clans on the left and hostile clans on the right—hover over a banner for the full breakdown.

## Parliamentary Blocs

A bloc is a political coalition of clans that vote together on bills and elections. The royal clan and Royal Kin may form or join blocs regardless of faction. A clan may belong to at most one bloc; each bloc requires at least two clans, and a parliament holds at most three blocs.

### Leadership and Naming

The clan with the most seats leads the bloc, changing automatically as seat counts shift. Upon formation, a bloc takes the name of its leader's city (falling back to another member's city if already taken in the same realm). Names do not change automatically thereafter, but can be edited by clicking the bloc window title. A bloc's overall stance is the seat-weighted average of its members.

### Formation, Mergers, and Departures

- **Win Over**: Unaligned clan heads or bloc leaders may initiate a *Win Over* plot (5 gold) to raise a target clan's opinion (up to 60 favor, decaying over time). At 40 opinion toward the bloc, the target joins—or forms a new bloc if both are unaligned, logged in the world history. Clans already in a bloc require a substantially higher opinion of the new bloc to switch sides.
- **Counterbalancing**: When one bloc grows dominant, other clans coalesce more readily—against a bloc holding 40% of seats, the joining threshold drops to 20 opinion.
- **Merge Blocs**: When one bloc outnumbers the other two, and the two smaller blocs prefer each other over the dominant rival, either leader may initiate a *Merge Blocs* plot. Upon completion, the smaller bloc merges into the larger and adopts its name.
- **Leave Bloc**: A non-leader member whose opinion of its bloc falls below 0 may plot to leave (aborting if opinion recovers above 10). If a departure leaves a single clan, the bloc dissolves.

### Bloc Voting and Internal Friction

Blocs vote as a unified whole according to collective interest, the sponsor's bloc always votes in favor, and unaligned clans vote individually. When a bloc wins a vote, non-leader members update their opinion of the bloc leader: members forced to vote against their preference record a grudge (up to 30), while aligned members record a favor (up to 20). Losses incur no internal friction.

When two blocs vote on opposite sides of a bill, every clan in the losing bloc records a grudge against every clan in the winning bloc (up to 30). Over time, mutual grudges lock the blocs into rigid rival camps and can ignite [Factional Strife](situations.md#factional-strife).

In republican consul elections, each bloc fields a single candidate backed by all its seats, and defeated blocs record grudges against the victor's bloc.

## Bills and Voting

- **Sessions**: Parliament convenes every 4 to 6 years to vote on one bill drafted at the close of the previous session. The parliament window displays the sponsoring clan and time remaining.
- **Drafting**: The most dissatisfied clans with the largest seat shares are most likely to draft a bill proposing their highest-priority policy change. If no clan desires a change, no bill is drafted.
- **Voting**: Each clan's preferred option depends on both its political stance and practical circumstances—coastal clans favor Sea Power, inland clans favor Land Power, rulers of foreign populations favor Local Customs, centralization benefits the crown while hurting provincial clans, martial heads favor expansion and armament, administrative heads favor centralization and Meritocracy, diplomatic heads favor peace, Feudalism, and leniency toward foreign populations and vassals, war encourages armament, and the ruling clan favors heavier vassal tribute while provincial clans and relatives of vassal rulers prefer it lighter. Clans vote in favor if a bill moves policy closer to their preference; high opinion of the sponsor can sway close votes. Bills pass by simple majority (changing the form of government requires a three-quarters supermajority).
- **Ruler Caution**: Ruling clans weigh the risk of provincial unrest—pressing for centralization in stable prime years, and exercising restraint during decline or turmoil.

Enacted policies are recorded in the world log; disabling *Policy notices* in settings suppresses the top-left popup while preserving world history entries.

## Views and Player Intervention

### Parliament and Bloc Interfaces

- **Parliament Window**: The left panel shows the seat hemicycle, clan list, and stance chart (with the royal clan crowned and Royal Kin directly below); the right panel lists policies and the active bill. When blocs exist, the hemicycle displays bloc bands and names along the outer arc, with a **Show Blocs** toggle in the top right to switch between bloc and faction views. Any clan on the stance chart can be dragged directly, following the same rules as the **Politics** tab; seats and bill votes update accordingly.
- **Bloc Layer & List**: On the bottom *Noosphere & Life* bar, the **Bloc Layer** sits beside the Clan Layer (also accessible via Z/X cycling), coloring cities by bloc and opening the bloc window on click. Above it sits the **Bloc List**, summarizing every bloc worldwide with sorting by seats, clans, or kingdom.

### Player Controls

- **Draft or Withdraw**: Click any alternative policy option to replace the active bill; click the active policy to withdraw it.
- **Vote Preview**: Hover over a policy option to inspect projected votes for and against.
- **Vote Now / Enact by Decree / Withdraw**: Force an immediate vote, bypass parliament to enact a policy outright (provoking dissent among opposing clans), or withdraw any bill.
- **Enshrine in Charter**: Expand a policy and click the lock icon on the chosen option to mark it as **Charter**. Parliament will no longer propose changes to that policy, though clans still react to it in loyalty. Clicking the lock on a player-drafted bill enacts and enshrines it immediately; selecting another option removes it from the charter.

> **When Disabled**: Turning off *Parliament and policies* in settings disables all policies, reverts city taxes to vanilla tribute traits, halts vassal tribute, and removes policy-based dissent. Republican consul elections continue as normal.
