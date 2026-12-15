using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NangClicker.HexWave
{
    /// <summary>Scene-local enamel, route inlays and wave glints. No edits to shared terrain assets.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(100)]
    public sealed class EclipseArt : MonoBehaviour
    {
        private static readonly int ApproachId = Shader.PropertyToID("_Approach");
        private static readonly int TileId = Shader.PropertyToID("_Tile");
        private static readonly int SignalId = Shader.PropertyToID("_Signal");

        private struct Plate
        {
            public HexCellView cell;
            public Renderer renderer;
            public Material original;
            public Vector4 tile, signal, approach;
            public int gateBit;
        }

        private HexWaveManager map;
        private Camera view;
        private HexCoordinate[] gates;
        private HexCoordinate core;
        public bool Grove;
        ValeStage vale;
        public Sprite[] sigils;
        private Material enamel, sky, sparks, conduit;
        private GameObject sealRoot;
        private Mesh seals;
        private readonly List<Vector3> positions = new List<Vector3>(640);
        private readonly List<Vector4> coordinates = new List<Vector4>(640);
        private readonly List<Color> colours = new List<Color>(640);
        private readonly List<int> indices = new List<int>(960);
        private Mesh disc;
        private GameObject backdrop;
        private ParticleSystem glitter;
        private MaterialPropertyBlock properties;
        private Plate[] plates;
        private int highlights;
        private float nextFlicker;
        private readonly System.Random random = new System.Random(7349);

        public void Setup(HexWaveManager map, Camera cam, HexCoordinate[] gates, HexCoordinate core)
        {
            this.map = map;
            vale = map.GetComponent<ValeStage>();
            view = cam;
            this.gates = gates;
            this.core = core;
            properties = new MaterialPropertyBlock();
            enamel = new Material(Resources.Load<Shader>(Grove ? "GroveTerrace" : "EclipseEnamel"));
            sky = new Material(Resources.Load<Shader>(Grove ? "GroveForest" : "EclipseSky"));
            sparks = new Material(Resources.Load<Shader>("EclipseGlint"));
            CreateGlitter();
            CreateSeals();
            if (map.CellCount > 0) BindMap();
            map.TopologyRebuilt += Rebind;
        }

        public void HighlightGates(int mask) => highlights = mask;

        private void Rebind(HexWaveManager changedMap)
        {
            RestoreMaterials();
            BindMap();
        }

        private void BindMap()
        {
            float spacing = map.Spacing;
            Vector3 origin = map.CellsRoot.TransformPoint(core.ToLocalPosition(spacing));
            enamel.SetVector("_Origin", new Vector4(origin.x, origin.z, 1f / spacing, 0));
            plates = new Plate[map.CellCount];
            var bounds = new Bounds(core.ToLocalPosition(spacing), Vector3.zero);
            var routes = vale ? ValePaths.Lanes : GrovePaths.Lanes;
            for (int i = 0; i < plates.Length; i++)
            {
                ref var plate = ref plates[i];
                plate.cell = map.GetCellView(i);
                plate.renderer = plate.cell.TargetRenderer;
                var cell = plate.cell.Coordinate;
                bounds.Encapsulate(cell.ToLocalPosition(spacing));
                plate.original = plate.renderer.sharedMaterial;
                plate.renderer.sharedMaterial = enamel;
                // Eclipse has three straight lanes. Grove uses the same route arrays as enemy movement.
                int role = cell == core ? 4 : map.IsFixedBoundary(i) ? 1 : 0;
                var delta = core.ToLocalPosition(1) - cell.ToLocalPosition(1);
                int distance = cell.DistanceTo(core);
                if (vale && role == 1 && ValePaths.Landmark(cell) == 2) role = 5;
                if (Grove && role == 0 && (vale ? ValePaths.Road(cell) : GrovePaths.Road(cell)))
                {
                    for (int g = 0; g < routes.Length; g++)
                    {
                        var lane = routes[g];
                        int step = System.Array.IndexOf(lane, cell);
                        if (step < 0 || step+1 >= lane.Length) continue;
                        plate.gateBit |= 1 << g;
                        role = step == 0 ? 3 : 2;
                        distance = lane.Length - 1 - step;
                        delta = lane[step+1].ToLocalPosition(1) - cell.ToLocalPosition(1);
                        if (step == 0) continue;
                        var incoming = lane[step-1].ToLocalPosition(1) - cell.ToLocalPosition(1);
                        if (plate.approach == Vector4.zero)
                            plate.approach = new Vector4(incoming.x, incoming.z, 0, 0);
                        else if (Mathf.Abs(plate.approach.x-incoming.x) + Mathf.Abs(plate.approach.y-incoming.z) > .01f)
                        {
                            plate.approach.z = incoming.x;
                            plate.approach.w = incoming.z;
                        }
                    }
                }
                else if (!Grove && role == 0)
                    for (int g = 0; g < gates.Length; g++)
                    {
                        if (gates[g].DistanceTo(cell) + distance != gates[g].DistanceTo(core)) continue;
                        plate.gateBit = 1 << g;
                        role = cell == gates[g] ? 3 : 2;
                        break;
                    }
                delta.Normalize();
                plate.tile = new Vector4(delta.x, delta.z, distance, role);
                plate.signal.w = Sample();
                Apply(ref plate);
            }

            if (Grove)
            {
                if (backdrop == null)
                {
                    backdrop = new GameObject("Grove | Academy ruins", typeof(MeshFilter), typeof(MeshRenderer));
                    backdrop.transform.SetParent(map.CellsRoot, false);
                    disc = GroveScenery.Build(vale != null);
                    backdrop.GetComponent<MeshFilter>().sharedMesh = disc;
                    var forest = backdrop.GetComponent<MeshRenderer>();
                    forest.shadowCastingMode = ShadowCastingMode.Off;
                    forest.receiveShadows = false;
                    forest.sharedMaterial = sky;
                }
                backdrop.transform.localScale = Vector3.one * spacing;
                backdrop.transform.localPosition = (vale ? Vector3.zero : bounds.center) + Vector3.up * HexColumnMeshBuilder.TopDatum;
                if (vale) backdrop.SetActive(vale.EnableEnvironment);
                return;
            }

            float radius = bounds.extents.x / spacing + 1.1f;
            float height = bounds.extents.z / spacing + 1.3f;
            sky.SetFloat("_Radius", radius);
            sky.SetFloat("_Aspect", height / radius);
            sky.SetFloat("_Spacing", spacing);

            if (backdrop == null)
            {
                backdrop = new GameObject("Sidereal dial", typeof(MeshFilter), typeof(MeshRenderer));
                backdrop.transform.SetParent(map.CellsRoot, false);
                disc = new Mesh { name = "Eclipse sky" };
                float size = Mathf.Max(75f, 5 * Mathf.Max(radius, height)) * spacing;
                disc.vertices = new[]
                {
                    new Vector3(-size,0,-size), new Vector3(-size,0,size),
                    new Vector3(size,0,size), new Vector3(size,0,-size)
                };
                disc.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                backdrop.GetComponent<MeshFilter>().sharedMesh = disc;
                var renderer = backdrop.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sharedMaterial = sky;
            }
            backdrop.transform.localPosition = bounds.center + Vector3.up * .44f;
        }

        private void Apply(ref Plate plate)
        {
            if (Grove) properties.SetVector(ApproachId, plate.approach);
            properties.SetVector(TileId, plate.tile);
            properties.SetVector(SignalId, plate.signal);
            plate.renderer.SetPropertyBlock(properties);
        }

        private void LateUpdate()
        {
            if (plates == null || map == null || !map.IsInitialized) return;
            if (vale && backdrop && backdrop.activeSelf != vale.EnableEnvironment) backdrop.SetActive(vale.EnableEnvironment);
            if (seals != null) DrawSeals();
            bool flicker = Time.time >= nextFlicker;
            if (flicker)
            {
                nextFlicker = Time.time + .115f;
                if (Grove && (!vale || vale.EnableEnvironment))
                {
                    // Warm drifting pollen stays outside the grid and shares the spark budget.
                    float side = Sample() < .5f ? -1 : 1;
                    var position = backdrop.transform.TransformPoint(
                        new Vector3(side * ((vale ? 19 : 10.3f) + Sample() * 5), Sample()*1.25f, Sample()*(vale?29:17)-8.5f));
                    glitter.Emit(new ParticleSystem.EmitParams {
                        position = position, velocity = new Vector3(.13f,.27f,.01f),
                        startLifetime = 1.63f, startColor = new Color(1,.84f,.35f,.82f),
                        startSize = .11f + Sample()*.17f
                    },1);
                }
            }
            float fraction = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            for (int i = 0; i < plates.Length; i++)
            {
                ref var plate = ref plates[i];
                float active = (highlights & plate.gateBit) != 0 ? 1 : 0;
                if (flicker && active > 0 && plate.tile.w == 3)
                    Emit(plate.cell.SurfacePoint, new Color(1,.57f,.17f), .72f);
                // Follow the interpolated physical wave, excluding static terrain and turret raises.
                float crest = Mathf.Lerp(map.GetPreviousHeight(i), map.GetCurrentHeight(i), fraction);
                if (Mathf.Abs(crest) < .008f) crest = 0;
                float peak = Mathf.Max(Mathf.Clamp01(Mathf.Abs(crest) * 2.45f),
                    Mathf.MoveTowards(plate.signal.z, 0, Time.deltaTime * 3.9f));
                if (active == plate.signal.y && crest == plate.signal.x && peak == plate.signal.z) continue;
                if (Mathf.Abs(crest) > .18f && plate.signal.z < .44f)
                    Emit(plate.cell.SurfacePoint, new Color(.24f,.97f,1f), .31f);
                plate.signal = new Vector4(crest, active, peak, plate.signal.w);
                Apply(ref plate);
            }
        }

        private void CreateSeals()
        {
            if (sigils == null || sigils.Length < 3 || !sigils[0] || !sigils[1] || !sigils[2]) return;
            conduit = new Material(Resources.Load<Shader>("EclipseConduit"));
            conduit.SetTexture("_Outer", sigils[0].texture);
            conduit.SetTexture("_Runes", sigils[1].texture);
            conduit.SetTexture("_Core", sigils[2].texture);
            sealRoot = new GameObject("Conduit seals", typeof(MeshFilter), typeof(MeshRenderer));
            sealRoot.transform.SetParent(transform, false);
            seals = new Mesh { name = "Conduit seals" };
            seals.MarkDynamic();
            sealRoot.GetComponent<MeshFilter>().sharedMesh = seals;
            var renderer = sealRoot.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = conduit;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // A single draw for all seals and transfers. Read the real simulation timestamps so
        // pausing, restarting and dismantling an active network require no effect timers.
        private double castTime = double.NegativeInfinity;
        private Vector3 star;
        public void ClearStarfall() => castTime = double.NegativeInfinity;
        public void Starfall(HexCoordinate target)
        {
            castTime = map.World.Time;
            star = transform.InverseTransformPoint(map.GetSimulationSurface(target));
            for(int i=0;i<18;i++)
            {
                var offset = Quaternion.Euler(0,i*20,0)*Vector3.forward*(map.Spacing*1.25f);
                Emit(transform.TransformPoint(star+offset+Vector3.up*.35f),new Color(1,.72f,.33f),.48f);
            }
        }

        private void DrawSeals()
        {
            positions.Clear(); coordinates.Clear(); colours.Clear(); indices.Clear();
            var world = map.World;
            float unit = map.Spacing;
            float castAge = (float)(world.Time - castTime)/1.15f;
            if(!vale&&castAge>=0&&castAge<1)
            {
                float r = unit*Mathf.Lerp(1.1f,3.1f,1-Mathf.Pow(1-castAge,3));
                var tint = new Color(1,.71f,.29f,1-castAge);
                Quad(star+Vector3.up*.62f,Vector3.right*r,Vector3.forward*r,tint,castAge,0);
                Quad(star+Vector3.up*(.4f+castAge*2),Vector3.right*r*.65f,Vector3.forward*r*.65f,tint,1-castAge,0);
            }
            foreach (var entry in world.Turrets.States)
            {
                var tower = entry.Value;
                float emission = (float)(world.Time - tower.LastOutputTime);
                float charge = (float)(world.Time - tower.LastInputTime);
                bool fired = emission < .82f;
                float age = fired ? emission / .82f : charge / .41f;
                if (age < 0 || age >= 1 || !map.TryGetSurfacePoint(tower.Cell, out var surface)) continue;

                var tint = Color.Lerp(tower.Data.color.linear, Color.white, .13f);
                tint.a = Mathf.Clamp01(age * 10) * (1 - Mathf.SmoothStep(0, 1, age)) * (fired ? 1 : .44f);
                float radius = unit * Mathf.Lerp(.41f, fired ? .85f : .61f, 1 - (1-age)*(1-age));
                var centre = transform.InverseTransformPoint(surface);
                var lift = Vector3.up * ((.15f + .66f * age) * unit);
                Quad(centre + lift, Vector3.right * radius, Vector3.forward * radius, tint, age, 0);
                if (!fired || emission >= .36f || tower.Data.kind == HexTurretKind.RotaryRouter) continue;
                for (int k = 0; k < tower.Data.outputs.Length; k++)
                {
                    var next = tower.OutputCell(k);
                    if (!world.Turrets.TryGet(next, out var target)) continue;
                    bool connected = false;
                    for (int port = 0; port < target.Data.inputs.Length; port++)
                        if (target.InputCell(port) == tower.Cell) { connected = true; break; }
                    if (!connected || !map.TryGetSurfacePoint(next, out var destination)) continue;
                    float progress = emission / .36f;
                    var span = (transform.InverseTransformPoint(destination) - centre) * .5f;
                    var width = Vector3.Cross(Vector3.up, span).normalized * (.15f * unit);
                    tint.a = 1 - progress * progress;
                    Quad(centre + span + Vector3.up * (.5f * unit), span, width, tint, progress, 1);
                }
            }
            if (positions.Count == 0 && seals.vertexCount == 0) return;
            seals.Clear();
            if (positions.Count == 0) return;
            seals.SetVertices(positions);
            seals.SetColors(colours);
            seals.SetUVs(0, coordinates);
            seals.SetTriangles(indices, 0);
        }

        private void Quad(Vector3 centre, Vector3 x, Vector3 y, Color colour, float time, float strip)
        {
            int b = positions.Count;
            positions.Add(centre-x-y); positions.Add(centre+x-y);
            positions.Add(centre+x+y); positions.Add(centre-x+y);
            coordinates.Add(new Vector4(-1,-1,time,strip)); coordinates.Add(new Vector4(1,-1,time,strip));
            coordinates.Add(new Vector4(1,1,time,strip)); coordinates.Add(new Vector4(-1,1,time,strip));
            for (int i = 0; i < 4; i++) colours.Add(colour);
            indices.Add(b); indices.Add(b+1); indices.Add(b+2);
            indices.Add(b); indices.Add(b+2); indices.Add(b+3);
        }

        private void CreateGlitter()
        {
            var go = new GameObject("Wave sparks");
            go.transform.SetParent(transform,false);
            glitter = go.AddComponent<ParticleSystem>();
            glitter.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = glitter.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 192;
            main.startSpeed = 0;
            main.loop = true;
            main.playOnAwake = false;
            var emission = glitter.emission;
            emission.enabled = false;
            var shape = glitter.shape;
            shape.enabled = false;
            var colour = glitter.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.9f,.25f),new GradientAlphaKey(0,1)});
            colour.color = new ParticleSystem.MinMaxGradient(fade);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sparks;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            glitter.Play();
        }

        private float Sample() => (float)random.NextDouble();

        private void Emit(Vector3 point, Color color, float radius)
        {
            float angle = Sample() * 2 * Mathf.PI;
            var lateral = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            var settings = new ParticleSystem.EmitParams
            {
                position = point + (Vector3.up * .11f + lateral * radius) * map.Spacing,
                velocity = (Vector3.up * (.57f + Sample()) + lateral * .14f) * map.Spacing,
                startSize = Mathf.Max(.17f, view == null ? 0 : view.orthographicSize * .019f) * (1 + Sample()),
                startLifetime = .38f + Sample() * .52f,
                startColor = color
            };
            glitter.Emit(settings,1);
        }

        private void RestoreMaterials()
        {
            if (plates == null) return;
            foreach (var plate in plates)
            {
                if (plate.renderer == null || plate.renderer.sharedMaterial != enamel) continue;
                plate.renderer.sharedMaterial = plate.original;
                plate.renderer.SetPropertyBlock(null);
            }
        }

        private void OnDestroy()
        {
            if (map != null) map.TopologyRebuilt -= Rebind;
            RestoreMaterials();
            if (glitter != null) Destroy(glitter.gameObject);
            Destroy(backdrop);
            Destroy(disc);
            Destroy(sky);
            Destroy(enamel);
            Destroy(sparks);
            Destroy(sealRoot);
            Destroy(seals);
            Destroy(conduit);
        }
    }
}