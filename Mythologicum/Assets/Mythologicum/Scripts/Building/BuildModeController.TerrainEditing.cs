using UnityEngine;
using UnityEngine.InputSystem;
namespace Mythologicum
{
    public sealed partial class BuildModeController
    {
        private TerrainEditingPresentation terrainEditing;
        private LineRenderer terrainCursor;
        private Material terrainCursorMaterial;
        private bool terrainStroke;
        private float terrainBudget,flattenTarget;
        private string terrainMessage="";
        private void CreateTerrainEditingUI(Canvas canvas)
        {
            var settings=Resources.Load<TerrainDefinition>("Terrain/DefaultTerrain");
            terrainEditing=new TerrainEditingPresentation(canvas,SelectTerrainBrush,()=>SelectTool(Tool.None),settings!=null?settings.brush:null);
            var root=new GameObject("Terrain brush outline",typeof(LineRenderer));terrainCursor=root.GetComponent<LineRenderer>();
            terrainCursorMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")??gridMaterial.shader);
            terrainCursor.sharedMaterial=terrainCursorMaterial;terrainCursor.useWorldSpace=true;terrainCursor.loop=true;terrainCursor.widthMultiplier=.06f;
            terrainCursor.positionCount=64;terrainCursor.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;root.SetActive(false);
        }
        private void SelectTerrainBrush(TerrainBrushMode mode)
        {SelectTool(Tool.Terraform);terrainEditing.SetMode(mode);ResetTerrainStroke();}
        // The camera dispatches the wheel after checking menus, text entry and
        // pointer bounds. Always consume it at the limits to avoid accidental zoom.
        internal bool TryScrollTerrainBrush(float delta)
        {
            if (!isActiveAndEnabled || tool != Tool.Terraform || Keyboard.current?.shiftKey.isPressed == true)
                return false;
            terrainEditing.ScrollRadius(delta);
            terrainMessage = "";
            return true;
        }
        private string TerrainBrushControls() =>
            Loc.Format("habitat.terrain.brush_controls", Loc.Enum(terrainEditing.Mode), terrainEditing.Radius);
        private void ResetTerrainStroke(){if(terrainStroke)CommitConstructionAction();terrainStroke=false;terrainBudget=0;terrainMessage="";}
        private void ApplyTerrainBrush(Mouse mouse,Vector3 point)
        {
            float radius=terrainEditing.Radius/grid.CellSize;
            var pointer = new Vector2(point.x - grid.Origin.x, point.z - grid.Origin.z) / grid.CellSize;
            var center = TerrainBrushRules.SnapCenter(pointer, radius, terrainEditing.Mode);
            point.x = grid.Origin.x + center.x * grid.CellSize;
            point.z = grid.Origin.z + center.y * grid.CellSize;
            bool locked=TerrainBrushRules.IsSculpting(terrainEditing.Mode) && grid.Terrain.BrushTouchesFoundation(center,radius);
            terrainCursor.gameObject.SetActive(true);
            for(int i=0;i<64;i++)
            {float angle=i*Mathf.PI*2/64;var p=point+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius*grid.CellSize;
                p.y=grid.GroundHeight(p)+.14f;terrainCursor.SetPosition(i,p);}
            terrainCursorMaterial.color=locked?new Color(.95f,.18f,.1f):new Color(.15f,.9f,.95f);
            if (locked) status.text += "\n" + Loc.Text("park.build_mode_controller__terrain_editing.this_brush_touches_a_building_foundation_move_it_or_reduce");
            else if (terrainMessage != "") status.text += "\n" + terrainMessage;
            if(!mouse.leftButton.isPressed){ResetTerrainStroke();return;}
            if(mouse.leftButton.wasPressedThisFrame)
            {BeginConstructionAction("park.build_mode_controller__terrain_editing.edit_terrain");terrainStroke=true;flattenTarget=grid.GroundHeight(point)-grid.Origin.y;
                terrainBudget=.12f;}
            if(!terrainStroke)return;
            // Keep the original first click and strength per second, but sample drags more often.
            bool painting = TerrainBrushRules.TryBiome(terrainEditing.Mode, out var biome);
            terrainBudget += Time.unscaledDeltaTime;
            if (terrainBudget < (painting ? 1f / 30f : .06f)) return;
            float amount=terrainEditing.Strength*Mathf.Min(terrainBudget,.2f);terrainBudget=0;
            string reason;bool changed;
            if(painting)
                changed=grid.Habitat.PaintBiome(center,radius,biome,HabitatGroundEditable,out reason);
            else changed=grid.Terrain.TryEdit(grid,center,radius,amount,terrainEditing.Mode,flattenTarget,out reason);
            if(changed)terrainMessage="";
            else terrainMessage=reason;
        }
    }
}
