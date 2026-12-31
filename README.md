# TimeLoom

A portable Windows x64 mouse and keyboard timeline editor. Run `build.cmd` with the .NET Framework 4.8 Windows compiler installed, then open `TimeLoom.exe`.

Run the EXE from any folder or USB drive. To take your profiles and shortcuts with you, copy the `TimeLoop Data` folder next to the EXE. The destination must be writable to save changes. Recorded positions are screen coordinates, so check them if you move to a different display setup.

## First loop

1. Double-click an empty spot on a timeline. When the editor hides, click a screen position to capture it. Escape cancels the picker.
2. Select a marker to change the action, timestamp or target. Drag it to adjust timing. Type an interval from 1 to 60,000 in **Snap (ms)** and press Enter, or choose a preset using the arrow. The default grid is 200 ms. Each profile saves its own interval. Hold Shift to bypass snapping. Use the zoom buttons or Ctrl + mouse wheel for finer adjustments. Shift + wheel scrolls horizontally. Select an entry in the Actions list to reach crowded markers.
3. Hover over a marker to preview the saved point. Matching coordinates share a color. For a live target, select **Follow cursor**.
4. Click **Add cycle** below the last row to add another. Click a row label to edit its duration or repeat count. Drag labels to reorder rows. Enabled rows play from top to bottom. Set **Loops** to 1 for a single pass or 0 for continuous playback.
5. Press **F6** and focus the target application within three seconds. Press **F6** again or **F12** to stop. The next run starts at the beginning. Both shortcuts can be changed in **Shortcuts**. If the toggle is taken, the Start button shows the temporary alternate key.

The compact display shows row progress, elapsed time and completed loops. Switching applications pauses playback and releases active holds. Continuing uses the newly selected application. Saved points are absolute desktop coordinates. Timing depends on Windows scheduling.

For one repeating click, place it at 0 ms and set the cycle length to the desired interval. The **?** button at the bottom right starts a guided tour over the editor. Use **Back** and **Next** or the arrow keys to navigate, and **Esc** to exit.

## Profiles

Type a name in the profile box and click **Save** or press Ctrl+S. Click the arrow beside the profile name to open a saved profile. The app copies settings from the previous version's `%LOCALAPPDATA%\TimeLoop` folder when no portable data folder exists.
