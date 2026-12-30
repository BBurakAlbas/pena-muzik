# Does the queue have time for a solo?

**Pena Müzik** · Systems design · Unity 6

The demo booth is empty and two customers are waiting at the till. Playing a solo can give both customers more patience. The catch is that they have to stay until you finish.

![Shop diagram showing a guitarist in the demo booth and the patience meters of two people in the checkout queue.](./solo.svg)

*A five-second solo in the shop. The green bars show the patience customers regain at the end.*

## The cost of leaving the till

While you play, you cannot move or ring up a sale. A browsing customer loses 0.45 patience points per second. Someone in the queue loses 1.4. The same five seconds cost a shopper **2.25 points** on the floor and **7 points** at checkout.

When the solo ends, nearby customers regain up to 15 points each, capped at their starting patience. The booth has a 25-second cooldown from the start of the solo.

| Patience at the start | After five seconds in line | After the solo |
| ---: | ---: | ---: |
| 20 | 13 | 28 if nearby |
| 20 | 13 | 13 if out of earshot |
| 6 | Leaves before the last note | Sale lost |

These examples use the five-second target duration, with no other events and room below the patience cap. Walking to the booth costs extra time.

## What the player can read

The patience bar appears as soon as a customer joins the queue. If one bar is nearly empty, serve that person first. If several customers still have time, a single solo can help the whole group. Where you put the booth matters because the effect only reaches customers within nine world units.

## What I would test

Try the same rush with the booth beside the till and then across the shop. Watch when players leave the counter and whether they can tell who heard the solo. If the range is hard to read, I would try a brief pulse around the booth as the last note lands.

### In the project

[Player controls during a solo](../Assets/Scripts/Actors/Player.cs#L66-L106) · [Booth cooldown](../Assets/Scripts/World/Booth.cs#L31-L44) · [Queue patience](../Assets/Scripts/Actors/Customer.cs#L94-L101) · [Range](../Assets/Scripts/Core/Game.cs#L496-L503) · [Recovery and walkouts](../Assets/Scripts/Actors/Customer.cs#L326-L352)

[Controls and setup in Turkish](../README.md)
