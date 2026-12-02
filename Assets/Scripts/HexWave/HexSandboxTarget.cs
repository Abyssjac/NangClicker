using JackyUtility;
using TMPro;
using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed class HexSandboxTarget : MonoBehaviour
    {
        [SerializeField] private HexWaveManager map;
        [SerializeField] private Key_HexEnemyPP enemyKey=Key_HexEnemyPP.Training;
        [SerializeField] private HexCoordinate[] route;
        [SerializeField] private bool moving;
        private HexEnemyProperty data;
        private TMP_Text label;
        private HexTrainingTarget stats=new HexTrainingTarget();
        private int segment;
        private float fraction;
        private double nextHurt,firstHit=-1;
        private Vector3 previousPosition,currentPosition;
        public HexCoordinate Cell { get; private set; }
        public HexTrainingTarget Statistics=>stats;
        public HexCoordinate[] Route=>(HexCoordinate[])route.Clone();
        public bool Moving { get=>moving;set=>moving=value; }
        public double Elapsed=>firstHit<0?0:System.Math.Max(0.001,map.World.Time-firstHit);
        public double AverageDps=>Elapsed>0?stats.totalDamage/Elapsed:0;

        public void Configure(HexWaveManager terrain,HexCoordinate[] waypoints,bool move)
        {map=terrain;route=waypoints;moving=move;Cell=route[0];}

        private void Start()
        {
            data=PropertyDatabaseManager.Instance.GetDatabase<HexEnemyDatabase>().GetByEnum(enemyKey);
            if(data==null||!data.infiniteHealth||data.sprite==null){Debug.LogError("Training enemy configuration is missing.",this);enabled=false;return;}
            var pivot=new GameObject("Training Slime",typeof(SpriteRenderer),typeof(HexFacingCamera));
            pivot.transform.SetParent(transform,false);
            var sprite=pivot.GetComponent<SpriteRenderer>();sprite.sprite=data.sprite;sprite.color=new Color(0.63f,0.94f,1);
            pivot.transform.localScale=Vector3.one*data.visualSize/data.sprite.bounds.size.y;
            var text=new GameObject("Damage statistics",typeof(TextMeshPro),typeof(HexFacingCamera));
            text.transform.SetParent(transform,false);text.transform.localPosition=Vector3.up*(data.visualSize+0.35f);
            label=text.GetComponent<TextMeshPro>();label.font=TMP_Settings.defaultFontAsset;label.fontSize=2.7f;
            label.alignment=TextAlignmentOptions.Center;label.rectTransform.sizeDelta=new Vector2(3.3f,0.7f);
            ResetTarget(true);
        }

        public void ResetTarget(bool resetPosition)
        {
            stats.ResetStats();firstHit=-1;
            nextHurt=map.World.Time;
            if(resetPosition){segment=0;fraction=0;Cell=route[0];currentPosition=previousPosition=map.GetSimulationSurface(Cell);}
            RefreshLabel();
        }

        private void FixedUpdate()=>Tick(Time.fixedDeltaTime);
        public void Tick(float dt)
        {
            if(data==null||map.World==null||map.World.HasFault)return;
            previousPosition=currentPosition;
            if(moving&&route.Length>1)
            {
                float movement=data.moveSpeed*dt;
                int transitions=0;
                while(movement>0&&transitions<route.Length)
                {
                    var from=route[segment];var to=route[(segment+1)%route.Length];
                    float length=Mathf.Max(0.001f,(to.ToLocalPosition(map.Spacing)-from.ToLocalPosition(map.Spacing)).magnitude);
                    float step=Mathf.Min(movement,(1-fraction)*length);fraction+=step/length;movement-=step;
                    if(fraction<0.99999f)break;
                    fraction=0;segment=(segment+1)%route.Length;transitions++;
                }
            }
            var a=map.GetSimulationSurface(route[segment]);
            var b=map.GetSimulationSurface(route[(segment+1)%route.Length]);
            currentPosition=Vector3.Lerp(a,b,fraction);
            if(map.TryGetCellAtWorld(currentPosition,out var cell))Cell=cell.Coordinate;
            if(map.World.Time+1e-7<nextHurt)return;
            var enemy=map.GetComponent<HexEnemyManager>();var damage=enemy!=null?enemy.DamageSettings:HexDamageSettings.Default;
            nextHurt=map.World.Time+damage.interval;
            if(!map.TryGetCellIndex(Cell,out int index))return;
            float height=map.GetDamageHeight(index);
            long before=stats.totalDamage;
            stats.coordinate=Cell;stats.Sample(height,damage,map.World.Time);
            // Only a short history is retained for an indefinitely running sandbox.
            while(stats.damageHistory.Count>0&&stats.damageHistory[0].x<map.World.Time-10)stats.damageHistory.RemoveAt(0);
            if(stats.totalDamage>before&&firstHit<0)firstHit=map.World.Time-damage.interval;
            RefreshLabel();
        }

        private void RefreshLabel()
        {
            if(label!=null)label.text=$"∞  ·  {stats.totalDamage} DMG\n<size=75%>MAX {stats.highestHit}  ·  {AverageDps:0.0} DPS</size>";
        }

        private void LateUpdate()
        {
            if(data==null)return;
            float blend=Time.timeScale==0?1:Mathf.Clamp01((Time.time-Time.fixedTime)/Time.fixedDeltaTime);
            var p=Vector3.Lerp(previousPosition,currentPosition,blend);
            if(map.TryGetSurfacePoint(Cell,out var surface))p.y=surface.y;
            transform.position=p+Vector3.up*0.03f;
        }
    }
}
