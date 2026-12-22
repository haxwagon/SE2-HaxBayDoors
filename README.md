# HaxBayDoors

Single-player prototype for Space Engineers 2. Load the SDK content and plugin together on a copy of a save. Select **HaxBayDoors · Bay doors** in the G menu. Assign the group once and press the same slot again to switch between outward doors and the fabrication bay. Press **R** to change size. Each size has a 3:1 opening, two 0.5 m end beams and a centerline on the half-meter grid. The two bay types share their mounting footprints.

| Size | Outer width × length | Clear width × length | Fabrication pit depth | Three centered cubes | Clearance per side / end |
| --- | --- | --- | --- | --- | --- |
| Small | 2.5 × 7.5 m | 2.167 × 6.5 m | 2.5 m | 2 m each | 8.3 cm / 25 cm |
| Large | 3.5 × 10 m | 3 × 9 m | 3 m | 2.5 m each | 25 cm / 75 cm |

Clearance assumes fully open doors and three cubes in a straight line, with no protruding blocks or attachments. The small opening width is rounded. For end walls, windows or doors, the **small** bay has a 1.5 × 2.5 m opening (3 × 5 half-meter blocks) at either end. The **large** bay has a 2.5 × 2.5 m opening (5 × 5) above a 0.5 m sill. Both have a centered 0.5 m conveyor on each of three beam faces and one on each tool wall. Check for existing attachments in the end frames before upgrading.

| Block | Depth | Operation | Power |
| --- | --- | --- | --- |
| Outward Bay Doors | 0.5 m | Two 6.5 m or 9 m leaves swing outward in 3 seconds. Allow 1.2 m or 1.6 m of unobstructed swing space. | 1 kW |
| Fabrication Bay | 2.5 m small or 3 m large, plus 0.5 m rim | Two segmented leaves roll into the long walls in 4 seconds. The rear is open for your deck and restraints. | 75 kW |

Use **F** on a closed door or at a jamb to operate the doors. Press it during travel to hold. **K** opens the Control Panel with separate **Open**, **Hold** and **Close** commands. Clear obstructions and give a new command to resume. Door travel is saved. Tool jobs start off after loading.

**Existing builds** — Test on a copy first. Large frames are 0.25 m narrower on each side. Small frames now extend another 0.75 m at each end and the small pit is 0.5 m deeper. Check for overlapping blocks, unsupported mounts and disconnected side conveyors before saving.

## Using the fabrication bay

1. Secure one separate grid in the pit. Keep other ships and people clear. The host grid and directly connected piston or rotor assemblies are protected. A separate friendly ship can still be ground down.
2. In Survival, stock the bay with components for welding or leave room for salvage. All eight 0.5 m conveyor ports share the 96-stack, 25,000 kg component inventory. Each tool wall has one near the back. Each end crossbeam has three centered ports facing the open end, the door opening and the pit. The exterior door face stays smooth. Keep attached conveyors clear of the shutter path. Creative skips component accounting.
3. Hold the doors at any position and choose **Weld** for incomplete blocks or **Grind** for salvage. The fixed wall tools work on one block at a time. Only blocks entirely inside the pit qualify. Door movement pauses work.
4. **Fully open both doors to feed a longer grid through the bay for grinding.** At any other position the entire grid must fit. If no eligible block remains, feed the next section and select Grind again. The bay does not switch to a different grid during a job.
5. Choose **Stop tools** before releasing restraints. If work stops for crew, ownership, power, supplies or capacity, check the block status, resolve the cause and select the tool again.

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
