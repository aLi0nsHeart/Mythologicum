# Creature transport

Keeper moves and expedition deliveries share the same procedural transport vehicle. Land and flying creatures use a cage; creatures with swimming enabled use a portable tank. Container dimensions come from the rendered creature, with padding and a minimum size. The animal is secured inside the cart, and the operator stands on its rear driving platform.

## In Unity

1. Sedate a creature, choose **Move**, and select an accessible destination. A keeper approaches, stops to assemble the cage/tank, drives it there, and unpacks it. Assembly raises the walls around the animal; wheels turn during travel. The container disappears after the animal is released.
2. Claim a specimen from an expedition centre. The temporary courier follows the same loading, transport and unloading sequence, then returns to the centre and despawns. It does not occupy an employee slot.
3. Aquatic creatures remain protected while inside a portable tank on land. Destinations must still support the species. Keeper access to water requires the existing swimming research and staff gates/ladders. A trained keeper can now transfer an aquatic creature between separate pools using a dry route between them.
4. Saving during assembly, travel or unpacking preserves the transport progress, keeper assignment and destination. Expedition stock is reserved once, and capture provenance remains attached to the delivered creature. Legacy delivery saves without container progress resume with an assembled transport.
5. Cancellation removes the vehicle and releases its operator. If an aquatic keeper transfer is interrupted on unsuitable land, it uses the original suitable pickup cell as its recovery position. Expedition courier failures retain the existing safe cancellation/reservation rules.

The vehicle follows the existing staff route graph, including authorized entrances. Its visuals are prototypes for a later vehicle art pass; this change does not add vehicle-width clearance or a separate road network.

Active carts follow their route directly, allowing the crate/tank to overlap crowds, gate posts and adjacent fence pieces. This prevents a large transport body getting permanently wedged at a one-tile gate. Normal walking staff retain crowd avoidance; the route still requires authorized gates and aquarium ladders. A same-cell correction waypoint is also valid, so resumed transports can recenter before continuing.

## Designer settings

Select `Assets/Mythologicum/Resources/Staff/CreatureTransport.asset` in the Project window. It controls:

- Assembly and unpacking duration.
- Padding around the rendered creature and minimum container dimensions.
- Wheel radius, deck thickness and spacing between cage bars.
- Operator spacing and transport speed multiplier.
- Tank water level and frame, deck, trim, glass and water colours.

The rig measures and builds its geometry once. Static pieces are combined into a few meshes; movement changes transforms rather than rebuilding meshes. Glass and water use the existing aquarium material resources, including the build-safe shader variants.

Both highwalk and underwater tunnel placement show a fence attachment marker before the first click and retain the selected start marker while choosing the other end.

Native integration scenarios are in `Tests/Staff/Unity/CreatureTransportNativeChecks.cs`. They run in a disposable Unity copy, exercising real staff jobs, model containment, cancellation, expedition reservations, aquatic delivery, cross-pool moves and scene save/load.
