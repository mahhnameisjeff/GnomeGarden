# Your own character in the garden

1. Copy the file of your character, for example `anna.glb`, into this folder.
2. Open the garden in Godot once. It reads the new file by itself, which can take a minute.
3. In Godot, at the bottom left under "FileSystem", right-click the folder `figures`, then "Create New", "Resource". Choose
   `Figure` and save it as `anna.tres`.
4. Double-click `anna.tres`. On the right, drag `anna.glb` onto "Model" and set the "Height" in meters. The gnome has 1.4.
   Save with Ctrl+S.
5. Open `Garden.tscn`, click in the list on the left on whoever should look like that, for example "Alwin", and drag
   `anna.tres` onto "Figure" on the right. Save, and press F5. Your character is there only when you play, not in the editor.

`alwin.tres` is an example: the gnome again, with other colors from `alwin.png`.

## Which files work

`.glb` and `.gltf`, and also `.fbx`, without any other program. A `.vrm` is a `.glb` with another ending: rename it to `.glb`.
A `.blend` works only when Blender is installed.

## What the model should have

Everything is found by its name. When something is missing, the character does it in a simpler way:

| It should have | Without it |
| --- | --- |
| an animation with "walk" in its name | it glides and bobs a little, in the pose of the file |
| an animation with "idle" in its name | it stands still, in the middle of a step |
| a bone with "head" in its name | it turns and nods as a whole |
| a mouth: a blend shape such as "jawOpen" or "A", or a bone with "jaw" in its name | it nods a little while it talks |
| blend shapes for the brows, such as "browInnerUp" | it shows its mood by the way it holds its head |

Many characters, above all `.vrm`, come without animations and stretch their arms out to the sides. Give them "walk" and "idle"
first, for example with Blender or Mixamo.

## When something looks wrong

- It walks sideways or backwards: set "Turn" to 90, -90 or 180.
- It is too dark: set "Lift" to about 1.3.
- The feet slide: change "Stride" a little, starting at 0.8. A smaller number makes the feet faster.
- It uses the wrong animation or bone: type the right name into "Walk", "Idle" or "Head".
- The gnome is there instead: Godot says why, below under "Debugger", "Errors".
