using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mythologicum
{
    public sealed partial class UrbanParkSurroundings
    {
        private BrickCityDefinition brickCity;

        private readonly Matrix4x4[] visibleBricks = new Matrix4x4[511];
        private readonly Plane[] brickPlanes = new Plane[6];
        public int BrickDrawCalls { get; private set; }

        private Material StreetMaterial(string name)
        {
            if (brickCity == null) return null;
            if (name == "City boulevards") return brickCity.street;
            if (name == "City pavements") return brickCity.pavement;
            return null;
        }

        private void DrawBrickCity(Camera camera)
        {
            BrickDrawCalls = 0;
            GeometryUtility.CalculateFrustumPlanes(camera, brickPlanes);
            var origin = root.transform.position;
            foreach (var pair in cityCache.BuildingsAndProps)
            {
                var (mesh, submesh, material) = pair.Key;
                int count = 0;
                foreach (var item in pair.Value)
                {
                    var bounds = item.bounds;
                    bounds.center += origin;
                    // A building just outside the picture can still shade the visible pavement.
                    bounds.Expand(bounds.size.y * 2);
                    if (!GeometryUtility.TestPlanesAABB(brickPlanes, bounds)) continue;
                    var matrix = item.matrix;
                    matrix.m03 += origin.x;
                    matrix.m13 += origin.y;
                    matrix.m23 += origin.z;
                    if (!SystemInfo.supportsInstancing || !material.enableInstancing)
                    {
                        Graphics.DrawMesh(mesh, matrix, material, 0, camera, submesh, null, ShadowCastingMode.On, true);
                        BrickDrawCalls++;
                        continue;
                    }
                    visibleBricks[count++] = matrix;
                    if (count == visibleBricks.Length) Flush();
                }
                if (count > 0) Flush();
                void Flush()
                {
                    Graphics.DrawMeshInstanced(mesh, submesh, material, visibleBricks, count, null,
                        ShadowCastingMode.On, true, 0, camera, LightProbeUsage.Off);
                    count = 0;
                    BrickDrawCalls++;
                }
            }
        }

        private void PlanBrickRow(UrbanCityStreets streets, int side, int row, float front, float width, float depth, Batch paving)
        {
            var facing = Quaternion.Euler(0, -90 * side, 0);
            var random = new System.Random(settings.citySeed + side * 971 + row * 131);
            float length = streets.SideLength(side);
            Vector3 At(float x, float distance) => streets.StreetPoint(side, x, distance) - grid.Origin;

            void Place(GameObject prefab, Vector3 position, Vector3 scale, float yaw = 0, Material palette = null)
            {
                var mesh = prefab.GetComponent<MeshFilter>().sharedMesh;
                var materials = prefab.GetComponent<MeshRenderer>().sharedMaterials;
                var matrix = Matrix4x4.TRS(position, facing * Quaternion.Euler(0, yaw, 0), scale);
                var bounds = new Bounds(matrix.MultiplyPoint3x4(mesh.bounds.center), Vector3.zero);
                for (int axis = 0; axis < 3; axis++)
                    bounds.size += new Vector3(Mathf.Abs(matrix[0,axis]), Mathf.Abs(matrix[1,axis]),
                        Mathf.Abs(matrix[2,axis])) * mesh.bounds.size[axis];
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    var key = (mesh, i, palette ?? materials[i]);
                    if (!cityCache.BuildingsAndProps.TryGetValue(key, out var batch))
                        cityCache.BuildingsAndProps.Add(key, batch = new List<(Matrix4x4, Bounds)>());
                    batch.Add((matrix, bounds));
                }
            }

            void Building(float x, float span, bool church, bool terrace)
            {
                var prefab = church ? brickCity.church : brickCity.houses[random.Next(brickCity.houses.Length)];
                var size = prefab.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                float inset = terrace ? 1.5f : 0;
                float height = church ? 22 : size.y;
                var scale = new Vector3((depth - inset) / size.x, height / size.y, span / size.z);
                // Doors face local -X in the source models.
                Place(prefab, At(x, front + (depth + inset) * .5f) + Vector3.down * .05f, scale,
                    90, church ? null : brickCity.palettes[random.Next(brickCity.palettes.Length)]);
            }

            // Follow the same intersections as the tram and pedestrian routes.
            int index = 0;
            foreach (var lot in streets.Lots(side, -front, length + front, width, row))
            {
                float x = lot.Center;
                int pattern = (index++ + side) % 4;
                bool terrace = row == 0 && pattern == 1 && lot.Width >= 7 && settings.pavementWidth >= 3.5f;
                Building(x, lot.Width, false, terrace);
                if (terrace)
                    paving.Box(At(x, front + .75f) + Vector3.up * .01f,
                        side % 2 == 0 ? new Vector3(lot.Width, .2f, 1.5f) : new Vector3(1.5f, .2f, lot.Width));
                if (row > 1 || settings.pavementWidth < 3.5f) continue;

                // The pedestrian path follows the middle of the pavement. Keep furniture
                // against the walls and put trees and lights next to the kerb.
                void Prop(GameObject prefab, float offset, float setback, float scale, float yaw = 0)
                {
                    Place(prefab, At(x + offset, front - setback) + Vector3.up * .11f, Vector3.one * scale, yaw);
                }
                float edge = lot.Width * .5f - .8f;
                if (row == 1)
                {
                    if (pattern % 2 == 0) Prop(brickCity.tree, 0, settings.pavementWidth - .7f, .9f);
                    continue;
                }
                if (pattern % 2 == 0) Prop(brickCity.lamp, -edge, settings.pavementWidth - .65f, .8f);
                float treeX = pattern % 2 == 0 ? 0 : edge;
                Prop(brickCity.tree, treeX, settings.pavementWidth - .7f, .82f, random.Next(360));
                Prop(brickCity.hedges[0], treeX, settings.pavementWidth - .7f, .8f);

                if (terrace)
                {
                    if (lot.Width >= 10)
                        Prop(brickCity.hedges[2], -edge, .4f, .85f, 90);
                    for (int seat = -1; seat <= 1; seat += 2)
                    {
                        float center = seat * 1.74f;
                        Prop(brickCity.parasol, center, 0, .7f);
                        Prop(brickCity.table, center, 0, .82f);
                        Prop(brickCity.chair, center - .72f, 0, .74f, 90);
                        Prop(brickCity.chair, center + .72f, 0, .74f, -90);
                    }
                }
                else
                {
                    Prop(brickCity.hedges[2], -lot.Width * .31f, .76f, .85f);
                    if (pattern == 3 && lot.Width >= 10)
                        Prop(brickCity.hedges[1], -.1f * lot.Width, settings.pavementWidth - .72f, .8f);
                    if (pattern == 2) Prop(brickCity.bench, lot.Width * .29f, .6f, .88f);
                }
            }

            // Frame exposed end walls from the side pavements without narrowing the rail corridor.
            if (row == 0 && settings.pavementWidth >= 3.5f)
            {
                foreach (float crossing in streets.Crossings(side, -front, length + front, row))
                {
                    if (crossing < -front || crossing > length + front) continue;
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        float x = crossing + sign * (streets.StreetWidth * .5f + settings.pavementWidth - 1.4f);
                        var basePoint = At(x, front + depth * .45f) + Vector3.up * .11f;
                        Place(brickCity.tree, basePoint, Vector3.one * .96f, 90 * sign);
                        Place(brickCity.hedges[2], basePoint, new Vector3(1.7f, .9f, 1), 90);
                    }
                }
            }

            // The outer squares have no cross streets or pedestrian paths.
            Building(-front - depth * .5f, depth, row == 0 && side % 2 == 0, false);
        }
    }
}
