# Economy balance audit

Costs are expressed per simulation minute. The actual GameScene catalogue and
`BuildingDefinition.Defaults()` use the same new rates; building geometry, model
assignments, construction prices, staff hiring fees and service prices are retained.

| Building | Construction | Base upkeep/min | Salary per employee/min |
| --- | ---: | ---: | ---: |
| Park entrance | 0 | 3.0 | - |
| Expedition centre | 500 | 5.4 | - |
| Kiosk | 250 | 3.0 | - |
| Goat dispenser | 150 | 2.4 | - |
| Rest area | 120 | 1.8 | - |
| Research centre | 600 | 6.0 | 9.0 |
| Mercenary headquarters | 450 | 4.8 | 12.0 |
| Zookeeper station | 350 | 3.6 | 6.0 |

All eight buildings total 30/min base upkeep. One researcher, one mercenary and
one keeper add 27/min. A 12-unit supply delivery refills a six-goat dispenser when
stock reaches two. At one goat per 20 seconds, uninterrupted consumption therefore
costs approximately 9/min, rather than 6/min: four consumed goats trigger a top-up.
Existing live-goat limits and pauses can reduce actual supply spending.

The resulting small-park overhead is about **66/min**. The old uniform upkeep and
salaries produced **147/min** under the same assumptions (48 base + 90 wages + 9
supplies). Fully staffing all three workplaces with five employees each now costs
about 174/min including base upkeep and continuous supplies, versus 507/min before.

## Revenue assumptions

The actual visitor profile offers a potential arrival every eight seconds per
entrance's worth of demand: 7.5 arrivals/min at neutral starting reputation with
one entrance. Each extra open entrance adds another 1x arrival multiplier, while
capacity still doubles per extra entrance. Reputation (including exhibit appeal),
safety and admission prices continue to adjust demand. Arrivals remain staggered
to at most one new visitor per simulation tick.

**DefaultVisitors > Mood > Patience Seconds** is now 240, with a 900-second absolute
maximum stay. Holding satisfaction at 71% gives about 278 seconds of patience
before type-specific modifiers; a fully satisfied ordinary guest can stay about
600 seconds. Needs, prices, weather and danger still affect actual stays. With a
30-visitor capacity, the ordinary 71% scenario permits about 6.48 admissions/min,
or 97.2/min at the starter ticket of 15, covering the modest 66/min overhead.
At the absolute fifteen-minute limit, ticket-only turnover is just two/min;
that deliberately conservative extreme needs service/attraction income or more
entrances. Longer satisfied stays must not be presented as ticket-only profit.

Very poor satisfaction without deaths reduces the potential demand multiplier to
0.7, giving 78.75/min admission revenue at accepted starter prices. Death penalties,
excessive prices, disconnected paths and blocked entrances can reduce revenue
further: profitable operation still requires a functioning park.

At five stars, fair admission is 40. With two open entrances, capacity is 60;
ten-minute happy visits permit six visitors/min and 240/min in ticket income,
enough to cover the 174/min fully staffed scenario. This is a planning estimate,
not a guarantee of attendance or a reason to hire all staff immediately.

A kiosk starts at 8 per meal and 3/min upkeep; 0.375 meals/min covers its base
upkeep. Its two service slots and three-second service time can handle baseline
arrivals. A free rest area costs 1.8/min and supports satisfaction and longer stays;
an optional accepted price of 3 covers its base upkeep at 0.6 completed rests/min.
Food/rest income is charged on completed service, so interrupted visits do not
create sales. Feeder supplies are an expense, not a visitor income source.

## Starting capital and progression

Starting capital remains 5,000. Buying all eight buildings costs 2,420; one hire in
each workplace adds 150. A team, North America permit and survey cost 720. The
food and rest technologies add 350. Together this is 3,640, leaving **1,360** before
optional advanced fences and subsequent expedition attempts. At 66/min, this is
over 20 minutes of overhead even with no admissions. The initial park needs fewer
buildings because kiosk and rest construction follow their technology unlocks.

`BalanceChecks` reads the actual visitor asset, checks startup, patience, capacity
and expansion assumptions, and runs the real finance/building accounting for ten
simulated minutes with a controlled ticket-sale workload and physical feeder-stock
top-ups. That ledger workload is not an attendance simulation. It also checks that
maximum staffing requires a developed park, rather than making every employee
slot immediately affordable. Further playtesting should tune these values as
visitor populations, additional services and species are expanded.

`VisitorAttendanceNativeChecks.Start` exercises actual admissions and visitor
movement for ten simulation minutes in a controlled healthy four-entrance park,
with a deliberately full three-actor animal/staff quota. It checks growth past
100 visitors, the 240 admission cap, closing an entrance without deleting guests,
price rejection, alarms, bounded arrivals and imported Unity balance settings.
