# HaxBayDoors

Single-player prototype for Space Engineers 2. Load the SDK content and plugin together on a copy of a save. Select **HaxBayDoors · Bay doors** in the G menu. Assign the group once and press the same slot again to switch between outward doors and the fabrication bay. Press **R** for a 2 × 5 m or 3 × 9 m opening. Outward door frames measure 3 × 6 m or 4 × 10 m. Fabrication bays share those footprints. A 0.5 m lintel and posts join the two tool walls at each end. Fit windows, walls or doors into the 0.5 m deep space under each lintel. Both sizes leave the back open.

| Block | Depth | Operation | Power |
| --- | --- | --- | --- |
| Outward Bay Doors | 0.5 m | Two 5 m or 9 m leaves swing outward in 3 seconds. Allow 1.1 m or 1.6 m of unobstructed swing space. | 1 kW |
| Fabrication Bay | 2 m small or 3 m large, plus 0.5 m rim | Two segmented leaves roll into the long walls in 4 seconds. The rear is open for your deck and restraints. | 75 kW |

Use **F** on a closed door or at a jamb to operate the doors. Press it during travel to hold. **K** opens the Control Panel with separate **Open**, **Hold** and **Close** commands. Clear obstructions and give a new command to resume. Door travel is saved. Tool jobs start off after loading.

## Using the fabrication bay

1. Secure one separate grid in the pit. Keep other ships and people clear. The host grid and directly connected piston or rotor assemblies are protected. A separate friendly ship can still be ground down.
2. In Survival, stock the bay with components for welding or leave room for salvage. Two side conveyors connect to the 96-stack, 25,000 kg component inventory. Creative skips component accounting.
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
