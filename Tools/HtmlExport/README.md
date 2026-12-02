# HTML export

Turns the HTML prototype into data Unity can import. It runs the prototype's own code in Node, so the world layout,
model shapes, colours and balance tables come straight from the source (nothing retyped by hand).

1. Run (Node 18+), from the Unity project folder:

       node Tools/HtmlExport/export.mjs "<path to the HTML game>/app/src" Assets/DropLands/Data/HtmlExport

2. In Unity: **DropLands > Import HTML Export (build all assets)**.
3. Optional: **DropLands > Validate Balance Against HTML** (checks the C# formulas against the export).

Re-importing refreshes generated meshes/prefabs and the world layout. ScriptableObjects that already exist keep their
values, and art slots that point at your own prefabs are left alone.
