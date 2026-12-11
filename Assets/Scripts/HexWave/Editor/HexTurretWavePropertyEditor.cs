using System.Collections.Generic;
using UnityEditor;

namespace NangClicker.HexWave.Editor
{
    [CustomEditor(typeof(HexTurretWaveProperty))]
    public sealed class HexTurretWavePropertyEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            bool path=(HexTurretWaveShape)serializedObject.FindProperty("shape").intValue==HexTurretWaveShape.SinglePath;
            bool directed=path&&serializedObject.FindProperty("oneShot").boolValue;
            var hidden=new List<string>{"m_Script"};
            if(!path)hidden.AddRange(new[]{"oneShot","pathEndMode"});
            if(!directed)hidden.AddRange(new[]{"maxOutputEnergy","maxPulseHeight","secondsPerCell","pulseDuration","heightCurve"});
            else hidden.AddRange(new[]{"pathEndMode","region","seeds","edgeDamping","absorptionWidth"});
            DrawPropertiesExcluding(serializedObject,hidden.ToArray());
            serializedObject.ApplyModifiedProperties();
            if(directed)EditorGUILayout.HelpBox("One forward pass, no reflection or distance damping. Energy is capped before splitting, then delivered once to the matching forward receiver. Max Pulse Height limits each contribution; independent pulses still add. Pulse Duration also affects periodic height damage.",MessageType.Info);
        }
    }
}
