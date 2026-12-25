# HaxBayDoors

Single-player prototype for Space Engineers 2. Load the SDK content and plugin together on a copy of a save. Assign **HaxBayDoors · Bay doors** from the G menu once. Press the same slot to cycle through **Outward Bay Doors**, **Fabrication Bay**, **Short Outward Bay Doors** and **Short Fabrication Bay**. Press **R** to change size while keeping the type and length. Both door types share the same mounting footprint for a given size and length.

| Size | Outer width × length | Clear width × length | Fabrication pit depth | Centered load | Clearance per side / end |
| --- | --- | --- | --- | --- | --- |
| Small short | 2.5 × 5 m | 2.167 × 4 m | 2.5 m | 2 × 2 m cubes | 8.3 cm / 0 cm |
| Small standard | 2.5 × 7.5 m | 2.167 × 6.5 m | 2.5 m | 3 × 2 m cubes | 8.3 cm / 25 cm |
| Large short | 3.5 × 6.5 m | 3 × 5.5 m | 3 m | 2 × 2.5 m cubes | 25 cm / 25 cm |
| Large standard | 3.5 × 10 m | 3 × 9 m | 3 m | 3 × 2.5 m cubes | 25 cm / 75 cm |

Clearance assumes fully open doors and a straight row of cubes with no protruding attachments. The small opening width is rounded. At both lengths the small fabrication bay has 1.5 × 2.5 m end openings (3 × 5 half-meter blocks). The large fabrication bay has 2.5 × 3 m openings (5 × 6). Each end has a 0.5 m beam at the doors and stays open down to the deck.

| Block | Depth | Operation | Power |
| --- | --- | --- | --- |
| Outward Bay Doors | 0.5 m | Two flush leaves swing outward in 3 seconds. Allow 1.2 m or 1.6 m of unobstructed swing space. | 1 kW |
| Fabrication Bay | 2.5 m small or 3 m large, plus 0.5 m rim | Two segmented leaves roll into the long walls in 4 seconds. The rear is open for your deck and restraints. | 75 kW |

Use **F** on a closed door or at a jamb to operate the doors. Press it during travel to hold. **K** opens the Control Panel with separate **Open**, **Hold** and **Close** commands. Clear obstructions and give a new command to resume. Door travel is saved. Tool jobs start off after loading.

**Large short bays** have 25 cm of clearance on all four sides of a centered 2.5 × 5 m load. On builds using the earlier 7.5 m frame, check the end attachments and conveyors. Both end beams move inward by 0.5 m. The side ports remain centered.

**Small short bays** fit a 4 m load exactly. Allow extra clearance for flying loads through the doors. On existing 5.5 m builds, check the end attachments and side conveyors after upgrading. Each end beam moves inward by 0.25 m, and the two side ports shift by 0.25 m to align with the half-meter grid.

## Using the fabrication bay

1. Secure one separate grid in the pit. Keep other ships and people clear. The host grid and directly connected piston or rotor assemblies are protected. A separate friendly ship can still be ground down.
2. In Survival, stock the bay with components for welding or leave room for salvage. All 20 small (0.5 m) conveyor ports share the 96-stack, 25,000 kg component inventory. Each long tool wall has two outward-facing rows of three ports. Both rows use the two corners and the center mounting cell. On even-length cell counts the center pair shares the original 0.25 m offset. Each end beam has one port facing out and one facing down into the pit. The posts at each end have a pair of ports facing each other across the lowest row. Keep attached conveyors clear of the shutter path. Creative skips component accounting.
3. Hold the doors at any position and choose **Weld** for incomplete blocks or **Grind** for salvage. The fixed wall tools work on one block at a time. Only blocks entirely inside the pit qualify. Door movement pauses work.
4. **Fully open both doors to feed a longer grid through the bay for grinding.** At any other position the entire grid must fit. If no eligible block remains, feed the next section and select Grind again. The bay does not switch to a different grid during a job.
5. Choose **Stop tools** before releasing restraints. If work stops for crew, ownership, power, supplies or capacity, check the block status, resolve the cause and select the tool again.

The optional HaxBuildHelper airtightness preview reads actual leaf travel, including a door held at a partial opening. It treats the frame and closed leaves as a barrier. Build your own end walls and deck to enclose a fabrication bay. Neither plugin depends on the other.

This revision works on real blocks. Projector support, pressure sealing and toolbar actions are future work. Verify clearance, resource use and salvage on a disposable test grid first.

## Local test

Run in PowerShell 7 from this folder with the Steam game and Mod SDK installed.

```powershell
./Build-Mod.ps1
./Test.ps1 -Plugin
./Play.ps1 -CheckOnly
./Play.ps1
```

For the shared test bed, run `../HaxCollars/Play.ps1 -WithHarvest -WithDocking -WithSolar -WithBayDoors` instead of the standalone launcher. The launcher copies the saved world into a new trial.


## Control panel groups

Select doors of different sizes together to open, hold or close them. Weld, Grind and Off appear when every selected bay has tools. Stop tools before changing between welding and grinding. Mixed groups with stock doors share Open and Close. Mixed means the selected blocks have different settings. Choose a value to apply it to the group.
