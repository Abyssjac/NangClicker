using System;
using System.Collections.Generic;
using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    [Serializable]
    public struct HexInitialTurret
    {
        public HexCoordinate cell;
        public Key_HexBuildablePP buildable;
        [Range(0,5)] public int direction;
    }

    [DefaultExecutionOrder(-20),DisallowMultipleComponent,RequireComponent(typeof(HexWaveManager))]
    public sealed class HexInitialTurretLayout : MonoBehaviour
    {
        [SerializeField] private List<HexInitialTurret> entries=new List<HexInitialTurret>();
        public IReadOnlyList<HexInitialTurret> Entries => entries;
        private HexWaveManager map;
        private bool started,applied;
        private void Awake(){map=GetComponent<HexWaveManager>();}
        private void OnEnable(){if(map==null)map=GetComponent<HexWaveManager>();map.TopologyRebuilt+=Rebuilt;}
        private void OnDisable(){if(map!=null)map.TopologyRebuilt-=Rebuilt;}
        private void Start(){started=true;TryApply();}
        private void Update(){if(!applied)TryApply();}
        private void Rebuilt(HexWaveManager _){applied=false;if(started)TryApply();}
        public void SetEntry(HexInitialTurret value)
        {
            value.direction=(value.direction%6+6)%6;
            for(int i=0;i<entries.Count;i++)if(entries[i].cell==value.cell){entries[i]=value;return;}
            entries.Add(value);
        }
        public bool RemoveEntry(HexCoordinate cell)=>entries.RemoveAll(e=>e.cell==cell)>0;
        public void RestoreAfterReset(){applied=false;TryApply();}
        [ContextMenu("Restore Initial Layout (Play Mode)")]
        public void RestoreInitialLayout()
        {
            if(!Application.isPlaying)return;
            GetComponent<SpellManager>()?.CancelCurrent();GetComponent<HexBuildManager>()?.ClearPlacedStructures();
            map.RemoveAllStructures();RestoreAfterReset();
        }
        private void TryApply()
        {
            var registry=PropertyDatabaseManager.Instance;
            if(!Application.isPlaying||map==null||!map.IsInitialized||registry==null)return;
            var db=registry.GetDatabase<HexBuildableDatabase>();if(db==null)return;
            applied=true;var occupied=new HashSet<HexCoordinate>();
            foreach(var entry in entries)
            {
                var data=db.GetByEnum(entry.buildable);
                if(!occupied.Add(entry.cell)||data==null||data.kind!=HexBuildableKind.Turret||
                    !map.TryGetCell(entry.cell,out var cell)||!cell.IsBuildableFloor||!map.PlaceStructure(entry.cell,data,entry.direction))
                    Debug.LogError("[Initial Turrets] Invalid or blocked placement at "+entry.cell,this);
            }
        }
    }
}
