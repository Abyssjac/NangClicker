using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed partial class GroveMage
    {
        readonly SpriteRenderer[] seals = new SpriteRenderer[3];
        readonly List<HexCoordinate> pulseReceivers = new(6);
        readonly LineRenderer[] portLights = new LineRenderer[6];
        readonly List<HexCoordinate> area = new(96);
        readonly HashSet<HexCoordinate> mask = new();
        readonly List<Vector3> points = new(3200);
        readonly List<int> triangles = new(5500);
        readonly List<Color> colors = new(3200);
        readonly Vector3[] corners = new Vector3[6];
        readonly Vector3[] orbit = new Vector3[96];
        Mesh areaMesh;
        MeshRenderer areaView;
        LineRenderer fieldEdge;
        readonly LineRenderer[] drifts = new LineRenderer[9];
        MaterialPropertyBlock ink;
        HexCoordinate focus;
        int fieldVersion, fieldSlot = -1;

        public IReadOnlyList<HexCoordinate> ValePreviewCells => area;
        public HexCoordinate? ValeTarget => fieldSlot < 0 ? null : focus;
        public IReadOnlyList<HexCoordinate> ValePulseReceivers => pulseReceivers;
        public float ValeRuneDiameter { get; private set; }

#if UNITY_EDITOR
        public void AssignValeArt()
        {
            const string root = "Assets/_Visuals/";
            T Load<T>(string path) where T : Object =>
                UnityEditor.AssetDatabase.LoadAssetAtPath<T>(root + path) ??
                throw new System.InvalidOperationException("Missing Vale art: " + path);

            idle = Load<Sprite>("CharSide/Char_Idle_0.png");
            frames = new Sprite[9];
            for (int i = 0; i < frames.Length; i++) frames[i] = Load<Sprite>("CharSide/Char_Chant_" + i + ".png");

            // Reuse the authored UV centres, not this style's particles or fade behaviour.
            stacked = Load<MagicCircleStyle>("PlaceHolders/MagicCircles/MagicCircleStyle_StackedRound.asset");
            string[] order = { "outercircle", "middlecircle", "innercircle" };
            for (int i = 0; i < order.Length; i++)
                if (stacked.layers[i].sprite != Load<Sprite>("Ruins/" + order[i] + ".png"))
                    throw new System.InvalidOperationException("Unexpected Vale rune layer " + i);
        }
#endif

        void SetupValeEffects()
        {
            ink = new MaterialPropertyBlock();
            for (int i = 0; i < seals.Length; i++)
            {
                var layer = stacked.layers[i];
                var sr = seals[i] = GroundSprite("Vale • " + layer.sprite.name, layer.sprite);
                sr.sharedMaterial = stacked.material;
                sr.sortingOrder = i;
            }
            for (int i = 0; i < 6; i++)
                corners[i] = new Vector3(Mathf.Cos(i * Mathf.PI/3), 0, Mathf.Sin(i * Mathf.PI/3));
            var go = Child("Vale • target cells").gameObject;
            areaMesh = new Mesh { name = "Vale • spell footprint" };
            areaMesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = areaMesh;
            areaView = go.AddComponent<MeshRenderer>();
            areaView.sharedMaterial = body.sharedMaterial;
            var plain = new MaterialPropertyBlock();
            plain.SetTexture("_MainTex",Texture2D.whiteTexture);
            areaView.SetPropertyBlock(plain);
            areaView.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            areaView.enabled = false;
            for (int i = 0; i < portLights.Length; i++)
            {
                var arrow = portLights[i] = Child("Vale • Pulse inlet").gameObject.AddComponent<LineRenderer>();
                arrow.enabled = false;
                arrow.positionCount = 3;
                arrow.sharedMaterial = body.sharedMaterial;
                arrow.SetPropertyBlock(plain);
                arrow.numCornerVertices = arrow.numCapVertices = 3;
                arrow.sortingOrder = 4;
                arrow.widthMultiplier = map.Spacing * .092f;
                arrow.startColor = arrow.endColor = new Color(1, .8f, .24f);
            }
            fieldEdge = Child("Vale • gravity perimeter").gameObject.AddComponent<LineRenderer>();
            fieldEdge.loop = true;
            fieldEdge.positionCount = orbit.Length;
            fieldEdge.sharedMaterial = body.sharedMaterial;
            fieldEdge.enabled = false;
            for(int i=0;i<drifts.Length;i++)
            {
                var thread = drifts[i] = Child("Vale • inward current").gameObject.AddComponent<LineRenderer>();
                thread.positionCount=6;
                thread.sharedMaterial=fieldEdge.sharedMaterial;
                thread.startWidth=.012f*map.Spacing;
                thread.endWidth=.069f*map.Spacing;
                thread.numCapVertices=2;
                thread.enabled=false;
            }
        }

        void HideValePreview()
        {
            if (areaView) areaView.enabled = false;
            foreach (var sr in seals) if (sr) sr.enabled = false;
            foreach (var arrow in portLights) if (arrow) arrow.enabled = false;
            pulseReceivers.Clear();
            ValeRuneDiameter = 0;
            area.Clear();
            fieldSlot = -1;
        }

        void PreviewVale(HexCoordinate center)
        {
            if (fieldSlot != Selected || focus != center || fieldVersion != map.NavigationVersion)
            {
                focus = center;
                fieldSlot = Selected;
                fieldVersion = map.NavigationVersion;
                area.Clear();
                if (Selected == 2)
                {
                    // Gravity checks world distance, independent of tower line of sight.
                    ValeRuneDiameter = 2 * WellRadius;
                    int r = Mathf.CeilToInt(WellRadius * 2 / Mathf.Sqrt(3));
                    for (int a = -r; a <= r; a++)
                        for (int b = -r; b <= r; b++)
                        {
                            var offset = HexCoordinate.FromAxial(a,b);
                            if (offset.ToLocalPosition(1).sqrMagnitude <= WellRadius * WellRadius &&
                                map.IsMovable(center + offset) && center + offset != default)
                                area.Add(center + offset);
                        }
                }
                else
                {
                    // The wave and its footprint use the same region and origin.
                    var shape = map.GetTurretWave(Selected == 0 ? Key_HexTurretWavePP.Pulse : Key_HexTurretWavePP.Ring);
                    if (shape)
                    {
                        area.AddRange(shape.ResolveCells(map.World, center, 0, 6));
                        // Include the outer edges of the highlighted tiles. A narrow
                        // pocket clips the footprint, but should not shrink the seal to a dot.
                        float extent = 0, authored = 0;
                        var origin = center.ToLocalPosition(1);
                        foreach (var c in area)
                            extent = Mathf.Max(extent, (c.ToLocalPosition(1) - origin).sqrMagnitude);
                        foreach (var offset in shape.region)
                            authored = Mathf.Max(authored, offset.ToLocalPosition(1).sqrMagnitude);
                        ValeRuneDiameter = 2 * (.54f + Mathf.Max(Mathf.Sqrt(extent), .94f * Mathf.Sqrt(authored)));
                    }
                }
                BuildValeFootprint();
            }
            if (Charging) DrawValeCircle(center);
            else RefreshValeHeight();
        }

        // One dynamic mesh serves the entire preview. Its perimeter follows
        // the visible hexes, including the sides adjacent to blocking towers.
        bool SourceAt(HexCoordinate cell)
        {
            if (cell == focus) return true;
            if (Selected != 1) return false;
            var wave = map.GetTurretWave(Key_HexTurretWavePP.Ring);
            foreach (var seed in wave.seeds)
                if (focus + seed.offset == cell) return true;
            return false;
        }

        void BuildValeFootprint()
        {
            mask.Clear();
            mask.UnionWith(area);
            points.Clear();
            colors.Clear();
            triangles.Clear();
            var tint = Tint[Selected];
            void Add(float alpha)
            {
                points.Add(default);
                colors.Add(new Color(tint.r, tint.g, tint.b, alpha));
            }
            void Triangle(int a,int b,int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }
            foreach (var c in area)
            {
                int v = points.Count;
                float alpha = c == focus ? .46f : ValePaths.Road(c) ? .25f : .18f;
                for (int i = 0; i < 6; i++) Add(alpha);
                for (int i = 1; i < 5; i++) Triangle(v, v + i, v + i + 1);
                for (int i = 0; i < 6; i++)
                {
                    float edge = c == focus ? 1 :
                        mask.Contains(c.GetNeighbor((7-i)%6)) ? .34f : .97f;
                    int p = points.Count;
                    Add(edge); Add(edge); Add(edge); Add(edge);
                    Triangle(p,p+1,p+2);
                    Triangle(p+1,p+2,p+3);
                }
                if (SourceAt(c))
                {
                    int p=points.Count;
                    for (int k=0;k<4;k++) Add(.99f);
                    Triangle(p,p+1,p+2);
                    Triangle(p,p+2,p+3);
                }
            }
            areaMesh.Clear();
            RefreshValeHeight();
            areaMesh.SetColors(colors);
            areaMesh.SetTriangles(triangles, 0);
            areaView.enabled = area.Count > 0;
        }

        void RefreshValeHeight()
        {
            int v = 0;
            foreach (var c in area)
            {
                map.TryGetSurfacePoint(c, out var surface);
                var p = transform.InverseTransformPoint(surface + map.CellsRoot.up * (.042f * map.Spacing));
                float inner = map.Spacing * (c == focus ? .406f : .459f);
                float outer = map.Spacing * .525f;
                for (int i = 0; i < 6; i++) points[v++] = p + corners[i] * inner;
                for (int i = 0; i < 6; i++)
                {
                    var a = corners[i];
                    var b = corners[(i+1)%6];
                    points[v++] = p + a * inner;
                    points[v++] = p + b * inner;
                    points[v++] = p + a * outer;
                    points[v++] = p + b * outer;
                }
                if (SourceAt(c))
                {
                    float s = (c == focus ? .21f : .125f)*map.Spacing;
                    var at = p + Vector3.up * .012f;
                    points[v++] = at + Vector3.forward*s;
                    points[v++] = at + Vector3.right*s*.75f;
                    points[v++] = at - Vector3.forward*s;
                    points[v++] = at - Vector3.right*s*.75f;
                }
            }
            areaMesh.SetVertices(points);
            if (Selected == 0) RefreshPulsePorts();
        }

        // Only the locked centre supplies energy. A spreading wave may overlap
        // other ports, but they are not direct receivers. Recheck cooling every tick.
        void RefreshPulsePorts()
        {
            pulseReceivers.Clear();
            var world = map.World;
            map.TryGetSurfacePoint(focus, out var source);
            for (int d = 0; d < 6; d++)
            {
                var cell = focus.GetNeighbor(d);
                var arrow = portLights[d];
                arrow.enabled = false;
                if (!world.Turrets.TryGet(cell, out var tower) || tower.IsCooling(world.Time)) continue;
                for (int i = 0; i < tower.Data.inputs.Length; i++)
                {
                    if (tower.InputCell(i) != focus) continue;
                    pulseReceivers.Add(cell);
                    map.TryGetSurfacePoint(cell, out var end);
                    var forward = map.CellsRoot.TransformDirection(HexCoordinate.GetNeighborDirection(d).ToLocalPosition(map.Spacing));
                    var wing = Vector3.Cross(map.CellsRoot.up, forward) * .167f;
                    var root = source + forward * .38f;
                    root.y = Mathf.Max(source.y, end.y) + .21f * map.Spacing;
                    arrow.SetPosition(0, root + wing);
                    arrow.SetPosition(1, root + forward * .22f);
                    arrow.SetPosition(2, root - wing);
                    arrow.enabled = true;
                    break;
                }
            }
        }

        void DrawValeCircle(HexCoordinate center)
        {
            RefreshValeHeight();
            // A constant datum keeps the large seal level while waves ripple below it.
            var p = map.CellsRoot.TransformPoint(center.ToLocalPosition(map.Spacing, HexColumnMeshBuilder.TopDatum));
            float u = Progress;
            float t = Mathf.SmoothStep(0, 1, u);
            float diameter = ValeRuneDiameter * map.Spacing;
            bool ready = u >= 1;
            for (int i = 0; i < seals.Length; i++)
            {
                var sr = seals[i];
                var layer = stacked.layers[i];
                var sprite = sr.sprite;
                float speed = i == 0 ? 112 : i == 1 ? -164 : 232;
                float phase = speed * Seconds(Selected) * (1-u) * (1-.44f*u);
                var rot = map.CellsRoot.rotation * Quaternion.Euler(90, phase, 0);
                // All three Ruins textures use the same padded canvas. The visible
                // outer ring spans only 58.25% of its width, with an off-centre pivot.
                var shift = (sprite.pivot - Vector2.Scale(sprite.rect.size, layer.artworkCenter)) / sprite.pixelsPerUnit;
                float scale = diameter * sprite.pixelsPerUnit / (sprite.rect.width * layer.artworkWidth);
                float lift = (.47f + i * (.18f + .18f * (1-t))) * map.Spacing;
                sr.transform.SetPositionAndRotation(p + map.CellsRoot.up * lift + rot * ((Vector3)shift * scale), rot);
                sr.transform.localScale = Vector3.one * scale;
                ink.SetColor("_LayerTint", Color.Lerp(Tint[Selected], Color.white, ready ? .38f : .04f));
                // Keep the perimeter bright and leave the aim tile and input chevrons readable.
                float opacity = i == 0 ? .91f : i == 1 ? .48f : Selected == 0 ? .23f : .38f;
                ink.SetFloat("_LayerOpacity", (.44f + .22f * t + (ready ? .14f : 0)) * opacity);
                ink.SetFloat("_LayerEmission", ready ? 1.68f : .91f + .33f * t);
                sr.SetPropertyBlock(ink);
                sr.enabled = true;
            }
        }

        void ShowValeWell()
        {
            fieldEdge.enabled = true;
            UpdateValeWell();
        }

        void HideValeWell()
        {
            if (fieldEdge) fieldEdge.enabled = false;
            foreach(var thread in drifts) if(thread) thread.enabled=false;
        }

        void UpdateValeWell()
        {
            if (!fieldEdge.enabled) return;
            float seconds = enemies.GroveWellRemaining;
            if (seconds <= 0) { HideValeWell(); return; }
            // The field is circular even between cells. Keep the rim at its true
            // radius while the brightness pulses; no disappearing cast circle.
            float pulse = .5f + .5f * Mathf.Cos(seconds * 7);
            fieldEdge.widthMultiplier = (.04f + pulse * .035f) * map.Spacing;
            fieldEdge.startColor = fieldEdge.endColor = Color.Lerp(Tint[2], Color.white, pulse * .3f);
            var p = map.CellsRoot.TransformPoint(wellCenter.ToLocalPosition(map.Spacing, HexColumnMeshBuilder.TopDatum));
            for (int i = 0; i < orbit.Length; i++)
            {
                float a = i * 2 * Mathf.PI / orbit.Length;
                var v = p + (map.CellsRoot.right * Mathf.Cos(a) + map.CellsRoot.forward * Mathf.Sin(a)) * (map.Spacing * WellRadius);
                if (map.TryGetCellAtWorld(v, out var tile) && !tile.IsWall)
                    v.y = Mathf.Max(v.y, tile.SurfacePoint.y);
                orbit[i] = v + map.CellsRoot.up * (.095f * map.Spacing);
            }
            fieldEdge.SetPositions(orbit);
            // Flow exists only while the control field is active. No release decal.
            for (int j=0;j<drifts.Length;j++)
            {
                var thread=drifts[j];
                float age=Mathf.Repeat((WellDuration-seconds)*1.12f+j*.382f,1);
                thread.enabled=true;
                var head=Color.Lerp(Tint[2],Color.white,.6f);
                head.a=Mathf.Sin(age*Mathf.PI)*.93f;
                thread.startColor=new Color(head.r,head.g,head.b,0);
                thread.endColor=head;
                for(int i=0;i<6;i++)
                {
                    float t=Mathf.Max(0,age-(5-i)*.051f);
                    float rad=(1-.87f*t*t)*WellRadius*map.Spacing;
                    float angle=j*2.39996f+seconds*.39f-t*.8f;
                    var v=p+new Vector3(Mathf.Cos(angle)*rad,.14f*map.Spacing,Mathf.Sin(angle)*rad);
                    thread.SetPosition(i,v);
                }
            }
        }

        void DisposeValeEffects()
        {
            if (areaMesh) Destroy(areaMesh);
        }
    }
}