# Dynastic Cycle

The Dynastic Cycle tracks the rise and fall of great realms across four phases: **Renewal**, **Prime**, **Decline**, and **Collapse**. In Prime, vassals integrate, cities stay loyal, and armies fight with higher morale; in Decline, unrest spreads and provinces begin to revolt, culminating in a Great Rebellion. A dynasty that survives rebellion returns to Decline bearing lasting wounds, or may be overthrown by a general to begin anew.

## Eligibility

Any independent kingdom holding 6 or more cities directly—or ruling at least one vassal—enters the cycle. Vassals themselves do not have a cycle. Once in the cycle, a kingdom leaves it only when it falls below 3 directly held cities with no vassals, or becomes a vassal. The current phase appears as a kingdom trait and in the kingdom window subtitle (e.g., *Empire · Prime*).

## Mandate of Heaven

The **Mandate** drives the cycle on a 0–100 scale. Hover over the phase trait to inspect its exact value and breakdown.

Each year, the Mandate moves toward its **target Mandate**, determined by **governance** and **aging**:

### Governance Factors

| Factor | Raises Mandate When |
|---|---|
| City Loyalty | A high share of cities have non-negative loyalty |
| Ruler | The ruler has high Stewardship and Intelligence; drops sharply during a Vacant Throne |
| Vassals | Vassals maintain high Integration |
| Welfare | Few residents are homeless |
| Overstretched Overlord | Penalizes overlords with few direct cities ruling many vassals |
| Administration | [Administrative efficiency](treasury.md#administrative-efficiency) is high |

Once a realm enters Decline, the *Dynastic Decline* entry in the [Situations window](situations.md) displays the Mandate trajectory and each factor in detail.

### Aging: Decay and Scars

- **Decay**: Every dynasty accumulates decay over time—slower under sound governance, faster under neglect. Mild at first, decay accelerates sharply in later eras, ensuring even well-governed dynasties eventually face decline.
- **Scars**: Each Great Rebellion a dynasty survives leaves permanent scars that bring the next decline sooner. The [Purge of Decay](reform.md) also turns part of the decay into scars.

### Wars and Territory

War outcomes and territorial changes alter the Mandate directly (white peace has no effect):

| Event | Mandate Change |
|---|---|
| War Won | +5 (+2 for reparations-only treaties) |
| War Lost | −10 (−4 for reparations-only treaties) |
| City Captured | +1 |
| City Lost | −2 |
| Capital Lost | Additional −15 |

## The Four Phases

```
Renewal ──Mandate ≥ 70──▶ Prime ──Mandate < 50──▶ Decline ──Mandate < 20──▶ Great Rebellion ──▶ Collapse
   ▲                        ▲                       │  ▲                                           │
   │                        └─Mandate ≥ 70 (Restore)┘  └────────── Rebellion Suppressed ───────────┤
   └──────────────────────────────────── Seizure of Power ─────────────────────────────────────────┘
```

- **Renewal**: Begins at 60 Mandate when a realm qualifies. Reaches *Prime* at 70, or drops directly to *Decline* below 40.
- **Prime**: Falls into *Decline* if Mandate drops below 50.
- **Decline**: Triggers **Restoration** back to *Prime* if Mandate recovers to 70; triggers a **Great Rebellion** if Mandate falls below 20 or the capital is lost.
- **Collapse**: The aftermath of a Great Rebellion. Once all rebellion and independence wars end, a realm still holding 3 or more cities directly, or any vassal, returns to *Decline* at 45 Mandate; otherwise its cycle ends. Collapse carries a high risk of a [Mutiny Crisis](situations.md#mutiny-crisis).

**Change of Dynasty**: Occurs when a different clan takes the throne—through a general seizing power, an outside minister usurping the crown, or a new clan taking a Vacant Throne. Regardless of phase, a change of dynasty returns the realm to *Renewal*, but half of the old decay and scars remain: the more rotten the old realm, the shorter the new dynasty lasts, and only [reforms](reform.md) truly relieve it. Mandate starts at 60, or 45 for a general who took power by force. A general founding a Military Republic is treated the same way. A royal-kin usurpation or a republican coronation keeps the same clan in power and does not count as a change of dynasty.

## Phase Effects

| Effect | Renewal | Prime | Decline | Collapse |
|---|---|---|---|---|
| Vassal Opinion of Overlord | Slight bonus | Strong bonus | Penalty (scales with low Mandate) | Same as Decline |
| City Loyalty | — | Bonus | Penalty (scales with low Mandate) | Same as Decline |
| Vassal Integration | Slow gain | Slow gain | Loss (faster at low Mandate) | Faster loss |
| Vassal Independence Plots | Normal | Normal | No longer gated by power ratio | Same as Decline |
| Granting Rebel Cities | ~Half | Most | Few | Never |
| Demand Tribute | Allowed | Allowed | Disabled | Disabled |
| Associated Situations | — | Republics may trigger [Talk of Empire](situations.md#talk-of-empire) | Triggers Dynastic Decline | May trigger [Mutiny Crisis](situations.md#mutiny-crisis) |

These modifiers appear in breakdowns as *Prosperous fortunes*, *Fading fortunes*, and *Overlord's fortunes*. Early Decline is mild, but around 30 Mandate the least loyal cities begin breaking away piecemeal before a full Great Rebellion erupts.

**Army Damage**: National troop damage scales linearly with Mandate—+10% at 100, neutral at 50, and −25% at 0. Vanilla's ten-year *New Conquest* loyalty bonus is removed, with military victories rewarded through the Mandate instead.

## Restoration

Recovering to 70 Mandate during Decline triggers a **Restoration**, returning the realm to Prime and recording the event in the world log. Restoration does not remove accumulated decay; typically driven by consecutive war victories, Mandate will gradually drift downward again once fighting subsides.

## Great Rebellion

Triggered when Mandate falls below 20, the capital falls during Decline, or via the **Great Rebellion** power:

1. **Clan Uprisings**: Clans that resent the royal clan (or ruling consul's clan) rise up with their cities, starting with the most resentful.
2. **City Revolts**: Remaining cities with negative loyalty revolt independently, lowest loyalty first (requires at least 3 cities; uncapped, potentially leaving only the capital).
3. **Vassal Revolts**: Each vassal rolls to revolt based on Integration—newly subjugated vassals almost always rise, while provinces rarely do. Revolting vassals join the same rebellion war and negotiate peace separately; those forced to submit return to vassalage.

The rebellion war does not end the moment the realm is destroyed: vassals that fought at its side keep fighting the rebels until one side wins or they make peace.

The realm immediately enters *Collapse* with a top-banner alert. Disabling vanilla's *Rebellions* world law prevents automatic Great Rebellions (Mandate bottoms out in Decline), though the **Great Rebellion** god power still functions.

## Weak Overlords

After a Great Rebellion, an overlord often retains several vassals despite holding fewer than 6 direct cities. Such an overlord struggles to project authority: Mandate falls (*Overstretched*), vassal opinion drops (*Weak overlord*), and Integration erodes each year. Overlords reduced to three or four cities typically lose their vassals within decades unless they rebuild to 6 direct cities.

## Player Intervention and Settings

- **Mandate Power**: Advances a great power to the next phase (None → Renewal → Prime → Decline → Great Rebellion).
- **Trait Editor**: Swapping the cycle trait moves the realm directly into that phase.
- **Settings**: The *Dynastic Cycle* page lets you disable the cycle, toggle Mandate damage and each uprising type, and customize city and Mandate thresholds.
