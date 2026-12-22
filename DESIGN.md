# HaxBayDoors

## Frame geometry

Each end beam is 0.5 m thick and 0.5 m deep. Subtract both beams from the overall length, then divide the clear length by three to get the opening width. The outer widths span five and seven half-meter cells, so a small conveyor fits on the centerline. Keep the full beam thickness in both the static and moving collision models.

- Small frame 2.5 × 7.5 m, opening 13/6 × 6.5 m and jambs 1/6 m thick.
- Large frame 3.5 × 10 m, opening 3 × 9 m and jambs 0.25 m thick.

### Bay doors

Two rigid 6.5 m or 9 m leaves meet down the centre. Each swings outward by 90° on its long edge. Allow a 1.5 m swing radius plus skin and hinge clearance. Recess the hinges into the jambs so the open leaves leave the full aperture clear. Include a perimeter gasket and a mating centre seal. Future pressure support should register a sealed boundary only while both leaves are fully seated and intact.

### Fabrication bay

The end jambs widen to one 0.5 m cell each under the beams. This leaves 3 × 5 cells for infill on the small bay and 5 × 5 cells above a single-cell sill on the large bay. Both end frames stay outside the tool volume. A single recessed port profile serves all eight attachment faces.

The working pits measure 13/6 × 2.5 × 6.5 m and 3 × 3 × 9 m (width × depth × length). Leave the entire opposite face open, including collision and tool targeting. Players can mount their own deck, magnetic restraints and other hardware there. No built-in floor or clamp. Even after pressure support arrives, sealing this version will require a player-built back and ends.

Two segmented leaves follow 0.12 m or 0.18 m radius tracks into the long walls. Each half stows in the matching 2.5 m or 3 m wall. Keep the bend outside the opening and the storage tracks behind the tool faces. Check the moving joints at the corner against a 2.5 m wide load. Only the doors move.

Use a fixed array of recessed tool heads along each long wall. A starting layout of nine columns and three rows per wall puts opposing heads on a 1 m pitch. The farthest point in a nominal cell lies about 1.66 m from the nearest head. Validate actual coverage against the game’s block and projection targeting. Clip work to the pit even where neighbouring heads overlap and process a given block only once per work cycle.

## Operation

- Use F at a door or jamb, plus Control Panel and toolbar actions. Keep a jamb control usable when the doors are open.
- Sweep moving collision before advancing. If blocked, stop both leaves at the last clear position. A new command is required to resume.
- Offer Weld, Grind and Stop on the fabrication bay. Never run both tools at once. Allow work at any stationary door position. Only fully open doors allow progressive grinding of a longer workpiece. Always require every corner of each block to be inside the selected work volume. When the doors are even partially closed, require the entire target grid to fit before grinding. Suspend tools during door motion. Stop on loss of power, invalid target, or crew entry. Require deliberate restart after a safety stop or load.
- Supply components and return salvage through external conveyor ports. Pause on missing parts or full storage. Report the reason on the block. Respect survival costs, power and inventory capacity.
- Protect the bay, its supporting grid and player-installed restraints. Keep a captured workpiece distinct from the structure holding it. Never target a replacement grid automatically when a workpiece is removed.
- Treat projected construction as a separate compatibility test. Start with real unfinished blocks and damaged grids. Do not promise projector support before it works in game.

## First acceptance checks

Check open clearance and closure with a centred 2.5 m load, an off-centre obstruction and an engineer entering from either face. Test power loss, save and reload at partial stroke, reverse travel and mounting in different orientations. Exercise the centre, corners, end walls and back boundary of the pit. Confirm resource accounting, restraint protection and tool exclusion outside the bay. Verify that no door, tool head or visual effect crosses the player's back surface.
