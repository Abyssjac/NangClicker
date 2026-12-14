using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    [DisallowMultipleComponent]
    public sealed class MagicCircleBehaviour : MonoBehaviour
    {
        private sealed class LayerState
        {
            public MagicCircleLayer Settings;
            public SpriteRenderer Renderer;
            public float Angle;
            public float Opacity;
            public float Emission;
            public Color Color;
        }

        private static readonly int LayerTint = Shader.PropertyToID("_LayerTint");
        private static readonly int LayerOpacity = Shader.PropertyToID("_LayerOpacity");
        private static readonly int LayerEmission = Shader.PropertyToID("_LayerEmission");
        private readonly List<LayerState> layers = new List<LayerState>();
        private MaterialPropertyBlock properties;
        private MagicCircleStyle style;
        private HexWaveManager map;
        private HexPlayerMotor playerAnchor;
        private bool followsPlayer;
        private HexCoordinate cell;
        private float appearAt;
        private float progress;
        private float readySeconds;
        private float exitElapsed;
        private float exitDuration;
        private float exitFlash;
        private bool ready;
        private bool exiting;
        private ParticleSystem chargeParticles;
        private float particleRate;
        private Color particleTint;

        internal void Initialize(MagicCircleStyle circleStyle, HexWaveManager terrain, MagicCircleLayout.Placement placement, int direction)
        {
            style = circleStyle;
            map = terrain;
            cell = placement.Cell;
            appearAt = placement.AppearAt;
            properties = new MaterialPropertyBlock();
            float size = terrain.Spacing * placement.Size;
            transform.localScale = Vector3.one * size;

            foreach (var layer in style.layers)
            {
                if (layer?.sprite == null) continue;
                var layerObject = new GameObject(layer.sprite.name);
                layerObject.transform.SetParent(transform, false);
                layerObject.transform.localPosition = new Vector3(layer.localPosition.x, layer.localPosition.z, -layer.localPosition.y);
                float spriteWidth = layer.sprite.rect.width / layer.sprite.pixelsPerUnit;
                layerObject.transform.localScale = Vector3.one * (layer.scale / spriteWidth / Mathf.Max(0.01f,layer.artworkWidth));
                var renderer = layerObject.AddComponent<SpriteRenderer>();
                renderer.sprite = layer.sprite;
                renderer.sharedMaterial = style.material;
                renderer.sortingOrder = layers.Count;
                renderer.enabled = false;
                layers.Add(new LayerState
                {
                    Settings = layer,
                    Renderer = renderer,
                    Angle = layer.initialAngle - placement.AngleOffset - (layer.faceCastDirection ? direction * 60f : 0)
                });
            }
            UpdatePose();
            if (style.chargeParticles != null && style.layers.Count > 0)
            {
                float diameter = 0;
                foreach (var layer in style.layers)
                {
                    if (layer == null || layer.sprite == null || layer.scale <= diameter) continue;
                    diameter = layer.scale;
                    particleTint = layer.tint;
                }
                chargeParticles = Instantiate(style.chargeParticles, transform.position, terrain.CellsRoot.rotation, transform.parent);
                chargeParticles.transform.localScale = Vector3.one;
                var shape = chargeParticles.shape;
                shape.radius = size * diameter * 0.5f;
                particleRate = Mathf.Clamp(20 * Mathf.Sqrt(Mathf.Max(0.1f, shape.radius) / 0.5f), 14, 56);
                UpdateChargeParticles();
                chargeParticles.Play(true);
            }
        }

        internal void InitializeForPlayer(MagicCircleStyle circleStyle, HexWaveManager terrain, HexPlayerMotor player)
        {
            followsPlayer = true;
            playerAnchor = player;
            Initialize(circleStyle, terrain, new MagicCircleLayout.Placement(HexCoordinate.Origin, 0, 1), 0);
        }

        internal void SetCharge(float chargeProgress, bool isReady)
        {
            progress = Mathf.Clamp01(chargeProgress);
            ready = isReady;
        }

        internal void End(bool released)
        {
            if (exiting) return;
            StopChargeParticles(released);
            // Evaluate the most recent progress before fading, including release on the first READY frame.
            EvaluateCharge();
            if (!layers.Exists(layer => layer.Opacity > 0.001f))
            {
                Destroy(gameObject);
                return;
            }
            exiting = true;
            exitDuration = released ? style.releaseSeconds : style.cancelSeconds;
            exitFlash = released ? style.releaseFlash : 0;
            if (exitDuration <= 0)
                Destroy(gameObject);
            else
                DrawLayers(1, 1 + exitFlash, 0);
        }

        private void LateUpdate()
        {
            if (!UpdatePose())
            {
                Destroy(gameObject);
                return;
            }

            if (exiting)
            {
                exitElapsed += Time.unscaledDeltaTime;
                if (exitElapsed >= exitDuration)
                {
                    Destroy(gameObject);
                    return;
                }
                float remaining = 1 - exitElapsed / exitDuration;
                DrawLayers(remaining * remaining, 1 + exitFlash * remaining * remaining, Time.deltaTime);
                return;
            }

            if (ready) readySeconds += Time.deltaTime;
            EvaluateCharge();
            DrawLayers(1, 1, Time.deltaTime);
            UpdateChargeParticles();
        }

        private void UpdateChargeParticles()
        {
            if (chargeParticles == null) return;
            chargeParticles.transform.SetPositionAndRotation(transform.position, map.CellsRoot.rotation);
            float formation = progress < appearAt ? 0 : Mathf.InverseLerp(appearAt, 1, progress);
            if (ready) formation = 1;
            var emission = chargeParticles.emission;
            emission.rateOverTime = progress < appearAt ? 0 : particleRate * Mathf.Lerp(0.2f, 1, formation);
            var main = chargeParticles.main;
            Color color = Color.Lerp(particleTint, Color.white, 0.55f) * 2f;
            color.a = Mathf.Lerp(0.25f, 0.80f, formation);
            main.startColor = color;
        }

        private void StopChargeParticles(bool released)
        {
            if (chargeParticles == null) return;
            chargeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (!released)
            {
                var particles = new ParticleSystem.Particle[chargeParticles.particleCount];
                int count = chargeParticles.GetParticles(particles);
                for (int i = 0; i < count; i++)
                    particles[i].remainingLifetime = Mathf.Min(particles[i].remainingLifetime, style.cancelSeconds);
                chargeParticles.SetParticles(particles, count);
            }
            Destroy(chargeParticles.gameObject, released ? 2.2f : style.cancelSeconds);
            chargeParticles = null;
        }

        private void OnDestroy()
        {
            if (chargeParticles != null) Destroy(chargeParticles.gameObject);
        }

        private bool UpdatePose()
        {
            if (map == null) return false;
            Vector3 point;
            if (followsPlayer)
            {
                if (playerAnchor == null) return false;
                point = playerAnchor.FootPosition;
            }
            else if (!map.TryGetSurfacePoint(cell, out point)) return false;
            var grid = map.CellsRoot;
            transform.SetPositionAndRotation(point + grid.up * (map.Spacing * 0.035f),
                Quaternion.LookRotation(-grid.up, grid.forward));
            return true;
        }

        private void EvaluateCharge()
        {
            float circleProgress = Mathf.InverseLerp(appearAt, 1, progress);
            if (progress >= 1) circleProgress = 1;
            foreach (var layer in layers)
            {
                var config = layer.Settings;
                if (progress < appearAt || circleProgress < config.appearAt)
                {
                    layer.Opacity = 0;
                    continue;
                }
                float complete = config.completeAt > config.appearAt ? config.completeAt : 1;
                float layerProgress = circleProgress >= complete ? 1 : Mathf.InverseLerp(config.appearAt, complete, circleProgress);
                float formation = Mathf.SmoothStep(0, 1, layerProgress);
                var pose = config.localPosition;
                layer.Renderer.transform.localPosition = new Vector3(pose.x, pose.z,
                    -pose.y + config.riseFrom * (1 - formation));
                float width = layer.Renderer.sprite.rect.width / layer.Renderer.sprite.pixelsPerUnit;
                layer.Renderer.transform.localScale = Vector3.one *
                    (config.scale / width / Mathf.Max(0.01f,config.artworkWidth) * Mathf.Lerp(config.buildScale, 1, formation));
                layer.Opacity = Mathf.Clamp01(config.opacityOverCharge.Evaluate(layerProgress));
                layer.Emission = Mathf.Max(0, config.emissionOverCharge.Evaluate(layerProgress));
                layer.Color = config.tint * config.colorOverCharge.Evaluate(layerProgress);
                if (ready)
                    layer.Emission *= 1 + config.readyPulse * Mathf.Sin(readySeconds * style.readyPulseHz * 2 * Mathf.PI);
            }
        }

        private void DrawLayers(float opacity, float emission, float deltaTime)
        {
            foreach (var layer in layers)
            {
                float alpha = layer.Opacity * opacity;
                layer.Renderer.enabled = alpha > 0.001f;
                if (!layer.Renderer.enabled) continue;
                layer.Angle = Mathf.Repeat(layer.Angle - layer.Settings.degreesPerSecond * deltaTime, 360);
                var t=layer.Renderer.transform;
                t.localRotation=Quaternion.Euler(0,0,layer.Angle);
                var sprite=layer.Renderer.sprite;
                var center=Vector2.Scale(sprite.rect.size,layer.Settings.artworkCenter);
                var offset=(sprite.pivot-center)/sprite.pixelsPerUnit;
                var p=t.localPosition;
                var origin=layer.Settings.localPosition;
                t.localPosition=new Vector3(origin.x,origin.z,p.z)+t.localRotation*((Vector3)offset*t.localScale.x);
                properties.SetColor(LayerTint, layer.Color);
                properties.SetFloat(LayerOpacity, alpha);
                properties.SetFloat(LayerEmission, layer.Emission * emission);
                layer.Renderer.SetPropertyBlock(properties);
            }
        }
    }
}
