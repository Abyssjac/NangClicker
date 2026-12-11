using System.Collections.Generic;
using UnityEditor;

namespace NangClicker.HexWave.Editor
{
    [CustomEditor(typeof(HexTurretProperty))]
    public sealed class HexTurretPropertyEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var kind=(HexTurretKind)serializedObject.FindProperty("kind").intValue;
            var hidden=new List<string>{"m_Script"};
            if(kind==HexTurretKind.Cannon)hidden.Add("energyGain");
            else hidden.AddRange(new[]{"requiredEnergy","receptionEfficiency","outputEnergy","attackInterval"});
            bool attraction=kind==HexTurretKind.Cannon && (HexCannonEffect)serializedObject.FindProperty("cannonEffect").intValue==HexCannonEffect.Attraction;
            if(!attraction)hidden.AddRange(new[]{"attractionRadius","attractionSeconds","pullSpeed","sinkDepth","sinkTransitionSeconds"});
            if(kind!=HexTurretKind.Cannon)hidden.Add("cannonEffect");
            if(attraction)hidden.AddRange(new[]{"outputEnergy","wave","propagationLength","outputs","outputWeights"});
            if(kind!=HexTurretKind.Merger)hidden.Add("mergeWindow");
            if(kind!=HexTurretKind.Reservoir)hidden.Add("collectCount");
            DrawPropertiesExcluding(serializedObject,hidden.ToArray());
            serializedObject.ApplyModifiedProperties();
            if(kind==HexTurretKind.Cannon)
                EditorGUILayout.HelpBox("Charge is capped at Required Energy; overflow is discarded. A successful activation clears charge and consumes one durability. Broken towers need paid repair. Attraction takes over enemy movement without adding damage or wave energy.",MessageType.Info);
            else if(kind==HexTurretKind.Amplifier||kind==HexTurretKind.Redirector||kind==HexTurretKind.Splitter)
                EditorGUILayout.HelpBox("TransferPath now uses one-shot motion: shared energy/height limits, travel interval and pulse duration live on its Wave SO. Propagation Length counts floor cells; V uses the same geometry.",MessageType.Info);
        }
    }
}
