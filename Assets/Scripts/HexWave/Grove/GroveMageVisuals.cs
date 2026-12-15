using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed partial class GroveMage
    {
        [SerializeField] Sprite idle, rune, outer, halo;
        [SerializeField] Sprite[] frames;
        [SerializeField] MagicCircleStyle hex, round, stacked;
        static readonly Color[] Tint = { new(.46f, 1, .88f), new(1, .82f, .38f), new(.82f, .65f, 1) };
        Transform effects;
        SpriteRenderer mark, aim, well;
        LineRenderer reach;
        MagicCircleBehaviour circle;

#if UNITY_EDITOR
        public void AssignArt()
        {
            const string root = "Assets/_Visuals/";
            const string circles = root + "PlaceHolders/MagicCircles/";
            T Load<T>(string path) where T : Object =>
                UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new System.InvalidOperationException(path);
            idle = Load<Sprite>(root + "CharSide/Char_Idle_0.png");
            frames = new Sprite[9];
            for (int i = 0; i < frames.Length; i++)
                frames[i] = Load<Sprite>(root + "CharSide/Char_Chant_" + i + ".png");
            halo = Load<Sprite>(root + "PlaceHolders/PortraitRunes/big_rune.png");
            rune = Load<Sprite>(circles + "Circle_Runes.png");
            outer = Load<Sprite>(circles + "Circle_Outer.png");
            hex = Load<MagicCircleStyle>(circles + "MagicCircleStyle_Hex.asset");
            round = Load<MagicCircleStyle>(circles + "MagicCircleStyle_Round.asset");
            stacked = Load<MagicCircleStyle>(circles + "MagicCircleStyle_StackedRound.asset");
        }
#endif

        Transform Child(string title)
        {
            var t = new GameObject(title).transform;
            t.SetParent(transform, false);
            return t;
        }

        SpriteRenderer GroundSprite(string title, Sprite sprite)
        {
            var sr = Child(title).gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = body.sharedMaterial;
            sr.enabled = false;
            return sr;
        }

        void SetupEffects()
        {
            effects = Child("Chant effects");
            mark = GroundSprite("Wizard • foot", outer);
            aim = GroundSprite("Wizard • aim", outer);
            well = GroundSprite("Wizard • well", rune);
            reach = Child("Wizard • cast range").gameObject.AddComponent<LineRenderer>();
            reach.sharedMaterial = body.sharedMaterial;
            reach.loop = true;
            reach.widthMultiplier = .036f * map.Spacing;
            reach.numCornerVertices = 2;
            reach.positionCount = 6;
            reach.enabled = false;
        }

        void DrawGround(SpriteRenderer sr, Vector3 point, float diameter, Color tint, float speed)
        {
            if (!sr.sprite) return;
            sr.enabled = true;
            sr.color = tint;
            sr.transform.localScale = Vector3.one * (diameter * map.Spacing / sr.sprite.bounds.size.x);
            sr.transform.SetPositionAndRotation(point + Vector3.up * (.08f * map.Spacing),
                Quaternion.Euler(90, Time.time * speed, 0));
        }

        void Preview(bool inside, HexCoordinate hover)
        {
            reach.enabled = inside && Remaining(Selected) > 0;
            aim.enabled = false;
            if (!reach.enabled) return;
            var color = Tint[Selected];
            var center = map.GetSimulationSurface(Cell);
            reach.startColor = reach.endColor = new Color(color.r, color.g, color.b, .42f);
            for (int d = 0; d < 6; d++)
                reach.SetPosition(d, center + Vector3.up * .14f
                    + HexCoordinate.GetNeighborDirection(d).ToLocalPosition((CastRange(Selected) + .45f) * map.Spacing));
            if (!CanAim(hover)) color = new Color(1, .34f, .31f);
            DrawGround(aim, map.GetSimulationSurface(hover), 1.1f, color, -36);
        }

        void BeginCircle()
        {
            aim.enabled = reach.enabled = false;
            var style = Selected == 0 ? hex : Selected == 1 ? stacked : round;
            if (!style) return;
            var instance = new GameObject("Target sigil");
            instance.transform.SetParent(effects, false);
            circle = instance.AddComponent<MagicCircleBehaviour>();
            float size = Selected == 0 ? 1.7f : Selected == 1 ? 3.25f : WellRadius * 2;
            circle.Initialize(style, map, new MagicCircleLayout.Placement(target, 0, size), 0);
        }

        void EndCharge(bool success)
        {
            StopSound();
            if (vale) HideValePreview();
            if (circle) circle.End(success);
            circle = null;
            Charging = false;
            elapsed = 0;
        }

        void DrawActiveEffects()
        {
            releaseLeft = Mathf.Max(0, releaseLeft - Time.deltaTime);
            wellLeft = Mathf.Max(0, wellLeft - Time.deltaTime);
            well.enabled = wellLeft > 0;
            if (well.enabled)
            {
                var color = Tint[2];
                color.a = Mathf.Min(.88f, wellLeft * 2);
                DrawGround(well, map.GetSimulationSurface(wellCenter), WellRadius * 2, color, -48);
            }
        }

        public void PaintPortrait()
        {
            if (vale || !PortraitVisible || !body || !idle || Event.current.type != EventType.Repaint) return;
            float width = Screen.width, height = Screen.height;
            float scale = Mathf.Min(width / 1360, height / 900);
            float bottom = height + 2 * scale;
            float ratio = idle.rect.width / idle.rect.height;
            float h = Mathf.Min(height * .426f, width * .195f / ratio);
            float w = h * ratio;
            float release = releaseLeft / ReleaseTime;
            var tint = Tint[release > 0 ? releasedSpell : Selected];
            var original = GUI.color;
            var saved = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            // Keep the wizard visible when the camera pans behind her portrait.
            var view = cam.WorldToViewportPoint(player.transform.position);
            float alpha = view.x < .20f && view.y < .53f ? .26f : 1;
            float offset = Charging ? 6 * Progress : 12 * release;
            float breathe = Charging || release > 0 ? 0 : 1.8f * scale * Mathf.Sin(Time.time * 2.3f);
            var rect = new Rect(-.058f * w + offset * scale, bottom - h - breathe, w, h + breathe);
            var frame = idle;
            if (Charging || release > 0)
            {
                int i = Charging ? Mathf.FloorToInt(elapsed * 12) % frames.Length :
                    Mathf.RoundToInt(Mathf.Lerp(8, 4, release));
                frame = frames[i];
                var pivot = new Vector2(rect.center.x, bottom - h * .62f);
                float radius = w * (.51f + .08f * release);
                GUI.color = new Color(tint.r, tint.g, tint.b, alpha * (release > 0 ? release : .86f));
                GUIUtility.RotateAroundPivot(38 * Time.time, pivot);
                GUI.DrawTexture(new Rect(pivot.x - radius, pivot.y - radius, radius * 2, radius * 2), halo.texture);
                GUI.matrix = Matrix4x4.identity;
            }
            GUI.color = new Color(1, 1, 1, alpha);
            GUI.DrawTexture(rect, frame.texture);
            if (Charging)
            {
                var center = cam.WorldToScreenPoint(map.GetSimulationSurface(target));
                float x = Mathf.Clamp(center.x, 64 * scale, width - 64 * scale);
                float y = Mathf.Clamp(height - center.y - 67 * scale, 85 * scale, height - 155 * scale);
                var bar = new Rect(x - 56 * scale, y, 112 * scale, 29 * scale);
                GUI.color = new Color(.035f, .07f, .10f, .94f);
                GUI.DrawTexture(bar, Texture2D.whiteTexture);
                GUI.color = tint;
                GUI.DrawTexture(new Rect(bar.x, bar.yMax, bar.width * Progress, 3 * scale), Texture2D.whiteTexture);
                GUI.color = Color.white;
                hintStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                hintStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(14 * scale));
                hintStyle.normal.textColor = tint;
                GUI.Label(bar, Feedback, hintStyle);
            }
            GUI.matrix = saved;
            GUI.color = original;
        }
        GUIStyle hintStyle;
    }
}
