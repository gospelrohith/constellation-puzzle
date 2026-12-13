# Constellation Puzzle

Unity 6000.4.1f1 project using built-in Unity UI and C#.

1. Open this folder in Unity Hub.
2. Open `Assets/Scenes/ConstellationPuzzle.unity` and press Play.
3. Enter Month `10`, Day `08`, and Time `21:30`, then click **Calibrate**.
4. Click dials to rotate them by 45 degrees. Right-click to rotate backward.
5. Reconstruct the target constellation; click **Reset Chamber** or press **R** to restart.

The Windows build scene is already enabled in Build Settings. Use Unity's Build Profiles or Build Settings to select Windows and build.

The editor QA command is available at **Constellation > Run Puzzle QA**.

## Verification

The Unity editor QA pass passes for the date gate, pointer-based dial rotation, progress, all three valid puzzle solutions, success sequence, and reset. Run it from **Constellation > Run Puzzle QA** in the editor.
