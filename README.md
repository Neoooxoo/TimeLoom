# TimeLoop

A portable Windows x64 mouse and keyboard timeline editor. Run `build.cmd` with the .NET Framework 4.8 Windows compiler installed, then open `TimeLoop.exe`.

## First loop

1. Double-click an empty spot on a timeline. When the editor hides, click a screen position to capture it. Escape cancels the picker.
2. Select a marker to change the action, timestamp or target. Drag it to adjust timing. The default grid is 200 ms. Hold Shift to bypass snapping. Use the zoom buttons for finer adjustments.
3. Hover over a marker to preview the saved point. Matching coordinates share a color. For a live target, select **Follow cursor**.
4. Click a row label to edit its duration or repeat count. Drag labels to reorder rows. Enabled rows play from top to bottom. Set **Loops** to 1 for a single pass or 0 for continuous playback.
5. Press **F6** and focus the target application within three seconds. Press **F6** again or **F12** to stop. The next run starts at the beginning. Both shortcuts can be changed in **Shortcuts**.

The compact display shows row progress, elapsed time and completed loops. Switching applications pauses playback and releases active holds. Continuing uses the newly selected application. Saved points are absolute desktop coordinates. Timing depends on Windows scheduling.

## Profiles

Type a name in the profile box and click **Save** or press Ctrl+S. Choose a saved name and click **Open** to load it. Profiles and shortcut settings stay in `%LOCALAPPDATA%\TimeLoop`.

