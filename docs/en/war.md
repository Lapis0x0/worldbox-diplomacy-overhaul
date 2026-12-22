# War and Peace Talks

Diplomacy Overhaul adds war score tracking and negotiated peace treaties. Rather than fighting to total annihilation or ending in abrupt unconditional ceasefires, belligerents negotiate settlements scaled to battlefield results: white peace, reparations, ceded vassals, or submission.

## War Declarations

After concluding a war, a kingdom observes a cooldown before declaring another and weighs enemy strength before attacking. Both factors are set by [diplomatic tendencies](government.md#diplomatic-tendencies) and parliament's [Foreign Policy](policies.md#foreign-policy), counting total camp strength (overlord, vassals, and allies).

Vassals cannot declare war independently; see [Joint Warfare](vassals.md#joint-warfare).

## War Score

Every war tracks a live **war score** displayed in the war window and tooltip (such as *Attackers leading 35*, or *Even* when close). The window shows war score between the two war leaders based on three factors:

- **Cities Lost**: Share of starting cities lost—heavier losses create a deeper deficit.
- **Capital Captured**: Losing the starting capital imposes a major penalty.
- **Army Strength**: Superior forces grant a modest edge.

## Peace Talks

Peace talks are a diplomatic plot. After 3 years of war, a belligerent's ruler may initiate talks with the opposing war leader (costing 5 gold); vassals fighting alongside their overlord negotiate through their overlord.

- **Leading Side**: Initiates talks once war score meets its expectations. Bellicose rulers expect more, while prolonged fighting and heavy casualties gradually lower expectations.
- **Losing Side**: Increasingly likely to sue for peace as deficits mount and the war drags on.

When the plot completes, terms are evaluated against the current war score. If the score falls short of the leading side's expectations, the offer is rejected and fighting continues; in stalemated wars, mutual expectations decline until white peace is signed.

- **Full Peace vs. Separate Peace**: A treaty between both war leaders ends the entire war. Secondary participants may sign a separate peace with the enemy war leader, exiting alongside their vassals; because the main war continues, a separate peace can yield at most reparations.
- **Exceptions**: Total wars do not use peace talks; vanilla's *Friendship* power still enforces unconditional peace.

## Treaty Tiers

| War Score Lead | Treaty Terms |
|---|---|
| Below 20 | White Peace |
| 20 to 50 | Reparations |
| 50 to 80 | Reparations (slightly higher), Cede Vassals |
| 80 and above | Reparations (slightly higher), Submission, Cede Vassals |

- **Reparations**: The loser pays a share of its treasury and every city stockpile (base 20%) directly into the victor's treasury.
- **Cede Vassals**: Each of the loser's vassals bordering the victor's camp is evaluated for transfer. Diplomatic and ambitious victors take over vassals more readily; realms in Decline or Collapse cannot accept ceded vassals.
- **Submission**: The loser first folds its provinces back into its own realm, then becomes the victor's vassal at 0 Integration; any of its other vassals not taken by the victor become independent.

If the victor is itself a vassal, any ceded or subjugated realms swear fealty to the victor's overlord.

## Aftermath

- **Mandate**: Reparations grant +2 Mandate to the victor and −4 to the loser; Cede Vassals and Submission grant +5 and −10; white peace causes no change.
- **Humiliation in Defeat**: Reparations impose −20 opinion toward the victor, and Cede Vassals imposes −40, decaying over 10 years (not applied on Submission).
- **Records**: Treaties are logged in world history, and the war window displays the final terms and reparations breakdown.

## Wars of Independence

Vassal independence wars also conclude via peace talks. Only a **Submission** treaty returns the vassal to subjection; every other outcome grants full independence, with reparations settled normally.

## Sieges

Improved siege logic applies to all armies. In vanilla, a single surviving defender stalls capture progress at 5%. With Diplomacy Overhaul:

- **Active Clearing**: Attacking captains go after the nearest defender, city lord, ruler, or watchtower before moving to the city center. Vanilla counts each watchtower as 10 defenders, so towers keep blocking capture after the garrison falls and must be destroyed.
- **Overwhelming Assault**: When attackers inside a city outnumber defenders by at least 5 to 1, defenders can no longer halt capture progress and the city falls swiftly.

## Settings

On the **Peace Talks** settings page, you can disable peace talks (restoring vanilla peace negotiations), toggle *Cede Vassals* and *Submit in Defeat*, and tune minimum war length, war score thresholds, and reparations rates. The overwhelming siege ratio is located on the **Army** page.
