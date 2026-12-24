# Overlords and Vassals

A vassal is a semi-independent realm sworn to an overlord. Vassals retain their own ruler, cities, and armies, but march to war alongside their overlord and cannot independently declare war or form alliances. As Integration rises, a vassal evolves into a province and may eventually be brought under direct rule; if the overlord declines, vassals may plot for independence.

## Overlords, Vassals, and Camps

- **Interface & Map**: A vassal's kingdom window displays an *Overlord* row and a subtitle such as *Duchy · Overlord Name*. An overlord's window adds a *Vassals* row below Diplomacy, sorted by Integration (hover over any banner for Integration, opinion, and last year's tribute). On the map, vassal borders carry the overlord's color; provinces share the overlord's fill color, separated by a lighter provincial border.
- **Hierarchy Limits**: A vassal cannot hold vassals of its own, nor can an overlord become a vassal. If an overlord is destroyed, all its vassals go free.
- **Camps**: An overlord, its vassals, and its allies form a single camp. Members never declare war on one another, AI evaluates total camp strength when picking targets, and the Alliance map layer displays camps as unified blocs.

### Joint Warfare

- When an overlord is attacked, every vassal joins the defense.
- When an overlord declares war, each vassal joins based on Integration (minimum 30% chance); provinces always join.
- When [Factional Strife](situations.md#factional-strife) plunges an overlord into civil war, each vassal and province picks a side: march for the overlord, wait and see, or abandon it for the rebels. Good opinion and high Integration favor the overlord; shared clan, shared culture or a common border favor the rebels. Those who wait reconsider every year and tend to follow whoever is winning. Vassals that side with the rebels end up independent.
- When a vassal is attacked, its overlord intervenes.
- When a city rebels inside a vassal, the vassal fights the rebellion; the overlord joins based on Integration, and always intervenes for provinces.
- When the overlord makes peace and leaves a war, its vassals leave with it. If the overlord is destroyed mid-war, its vassals become independent but fight on, led by the strongest of them, and may each negotiate their own peace afterward.
- Aside from local rebellions, vassals never fight outside their overlord's wars.

If external intervention (such as a god power) places an overlord and vassal on opposing sides of the same war, vassalage ends immediately.

## How Vassals Are Created

| Method | Mechanism | Starting Integration |
|---|---|---|
| Submission in War | Defeated realm submits via peace treaty; see [War and Peace Talks](war.md#treaty-tiers) | Resentful |
| Ceded in Treaty | Loser transfers its vassals to the victor | Estranged |
| Demand Tribute | Great power pressures a weak neighbor to submit | Estranged |
| Failed Independence | Vassal loses its war of independence and resubmits | Resentful |
| Grant Rebel Cities | Overlord grants a rebelling city out as a vassal | Settled |
| Grant Conquests | Cities conquered beyond the city limit are granted to locals | United (Province) |
| Royal Appanage | Monarch grants distant cities to royal relatives | United (Hereditary Province) |
| Make Vassal (Power) | Player assigns overlord and vassal directly | Estranged |
| Release as Vassal (Power) | Player releases a non-capital city as a vassal | United (Province) |

- **Grant Rebel Cities**: Instead of fighting a rebel city, an overlord may grant it out as a vassal—common in Prime, rare in Decline, never in Collapse. Never applies to the capital or adjacent cities.
- **Grant Conquests**: Once at the city limit, newly conquered cities are usually transferred to an adjacent small vassal or released as a new vassal. Military Republics never grant conquests.
- **Vassal City Cap**: Vassals can expand to at most 3 cities through war; further conquests go to the overlord or another vassal, slightly lowering Integration.
- **Demand Tribute**: A strong ruler may press a bordering, peaceful, independent kingdom (with no vassals and non-negative opinion) if the demanding realm and its vassals exceed 3× the target camp's strength (2× for Empires). Unavailable during Decline or Collapse.
- **Royal Appanage**: Monarchies above their city limit may grant up to 3 of their farthest cities to royal family members (preferring the monarch's children).

Parliament's [Land Grants](policies.md#land-grants) policy adjusts the frequency of all grants.

## Integration

Integration measures how closely a vassal has merged into its overlord, shown as a kingdom trait (hover for exact value):

| Trait | Meaning |
|---|---|
| Resentful | Harboring bitter grievance against the overlord |
| Estranged | Distant and loosely bound |
| Settled | Gradually aligning with the overlord |
| United | Fully integrated as a province |

Integration updates yearly:

| Raises Integration | Lowers Integration |
|---|---|
| Overlord in Renewal or Prime | Overlord in Decline or Collapse (faster at low Mandate) |
| Bordering the overlord | Not bordering the overlord |
| Shared culture or religion | Different species |
| Rulers share the same clan | Vassal holds at least half as many cities as the overlord |
| Vassal policy *Loyal Subject* | Overlord holds fewer than 6 direct cities |
| Overlord wins a war | Overlord loses a war |
| | Overlord policy *Charter of Autonomy*, or vassal policy *Seek Autonomy* |

*Resentful* vassals integrate more slowly. Under a Prime overlord with shared borders and culture, a granted rebel city becomes a province in roughly 7 years, a tributary in ~18 years, and a conquered vassal in ~40 years. Once an overlord declines, provinces typically revert to ordinary vassals within a decade.

## Provinces

At *United* Integration, a vassal becomes a province:

- **Hereditary Province**: If the vassal ruler shares the overlord's clan (such as a royal appanage), it retains monarchy and hereditary succession under a **Prince**. If the overlord changes dynasty or the province's line dies out, it converts to an ordinary province.
- **Province**: Otherwise, it becomes a republic led by an elected **Governor**.

Both province types always join their overlord's wars, rarely revolt during Great Rebellions, and adopt the overlord's map color.

### Direct Rule and Border Cleanup

An independent overlord not in Decline or Collapse, with room beneath its city limit, may initiate a *Direct Rule* plot to annex provincial cities one by one (preferring bordering, high-Integration provinces)—or absorb the entire province if capacity allows. Together with *Royal Appanage*, this keeps an overlord's core territory balanced around its city limit. Overlords and provinces also tidy borders once a year, transferring enclaves surrounded by the other.

## Opinion and Independence

A vassal's opinion of its overlord includes dedicated modifiers:

- **Loyal to overlord**: Fixed positive baseline.
- **Overlord's fortunes**: Positive in Prime, negative in Decline (scaling with low Mandate).
- **Weak overlord**: Penalty when the overlord holds fewer than 6 direct cities.
- **Common enemy**: Applies only when the overlord defends the vassal from attack.
- **Policy modifiers**: From the overlord's [Vassal Policy and Vassal Tribute](policies.md#foreign-policies).

When an overlord enters Decline or Collapse—or becomes sufficiently weak relative to the vassal (higher Integration demands greater weakness)—the vassal ruler may initiate an **Independence Plot** to launch a war of independence. Low opinion, aggressive traits, and an overlord tied down in distant wars all increase the drive to break free.

Wars of independence end via peace talks: only a *Submission* treaty returns the vassal to subjection; any other outcome grants full independence. Vassals may also rise directly during a [Great Rebellion](cycle.md#great-rebellion).

## Player Intervention and Settings

- **God Powers**: Use *Make Vassal*, *Release as Vassal*, and *Incite Independence*; see [Powers, Plots and Settings](powers.md#vassal-powers).
- **Settings**: The *Vassals* page toggles grants and submission globally or individually, and lets you tune province thresholds, vassal city caps, grant chances, tribute power ratios, and minimum war-join rates.
