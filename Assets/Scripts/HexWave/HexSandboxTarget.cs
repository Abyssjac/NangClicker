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
        private HexCoordinate from, to, routeGoal;
        private int attractionId, routeVersion=-1;
        private readonly System.Collections.Generic.Dictionary<HexCoordinate,int> travelRoutes=new System.Collections.Generic.Dictionary<HexCoordinate,int>();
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
            var sprite=pivot.GetComponent<SpriteRenderer>();sprite.sprite=data.sprite;sprite.color=Color.white;
            pivot.transform.localScale=Vector3.one*data.visualSize/(data.sprite.bounds.size.y*Mathf.Clamp(data.visibleHeightFraction,0.01f,1));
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
            if(resetPosition){segment=0;fraction=0;Cell=from=to=route[0];attractionId=0;routeVersion=-1;currentPosition=previousPosition=map.GetSimulationSurface(Cell);}
            RefreshLabel();
        }

        private void FixedUpdate()=>Tick(Time.fixedDeltaTime);
        public void Tick(float dt)
        {
            if(data==null||map.World==null||map.World.HasFault)return;
            previousPosition=currentPosition;
            AdvanceMovement(dt);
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

        private void AdvanceMovement(float dt)
        {
            var attraction=map.World.Attraction.Select(Cell,attractionId);
            int owner=attraction!=null?attraction.Id:0;
            var goal=route[(segment+1)%route.Length];
            if(attraction==null && moving && route.Length>1 && (routeVersion!=map.NavigationVersion || routeGoal!=goal))
            {
                travelRoutes.Clear();routeGoal=goal;routeVersion=map.NavigationVersion;
                var queue=new System.Collections.Generic.Queue<HexCoordinate>();
                if(!map.World.IsBlocked(goal)){travelRoutes[goal]=0;queue.Enqueue(goal);}
                while(queue.Count>0)
                {
                    var c=queue.Dequeue();
                    for(int d=0;d<6;d++){
                        var next=c.GetNeighbor(d);
                        if(travelRoutes.ContainsKey(next)||map.World.IsBlocked(next))continue;
                        travelRoutes[next]=travelRoutes[c]+1;queue.Enqueue(next);
                    }
                }
            }
            var routes=attraction!=null?attraction.Routes:travelRoutes;
            if(owner!=attractionId && from!=to && routes.TryGetValue(from,out int a) &&
                (!routes.TryGetValue(to,out int b)||a<b))
            {var old=from;from=to;to=old;fraction=1-fraction;}
            attractionId=owner;
            float distance=(attraction!=null?attraction.Data.pullSpeed:moving&&route.Length>1?data.moveSpeed:0)*dt;
            for(int transitions=0;distance>0 && transitions<32;transitions++)
            {
                if(from==to)
                {
                    if(attraction==null && from==goal){segment=(segment+1)%route.Length;routeVersion=-1;break;}
                    if(!routes.TryGetValue(from,out int value)||value==0)break;
                    int best=value;
                    for(int d=0;d<6;d++){
                        var next=from.GetNeighbor(d);
                        if(routes.TryGetValue(next,out int v)&&v<best){best=v;to=next;}
                    }
                    if(from==to)break;
                }
                float length=map.Spacing;
                if(map.World.IsBlocked(to)){
                    fraction=Mathf.Max(0,fraction-distance/length);
                    if(fraction==0)to=from;
                    break;
                }
                float step=Mathf.Min(distance,(1-fraction)*length);fraction+=step/length;distance-=step;
                if(fraction<0.999999f)break;
                from=to;fraction=0;
            }
            currentPosition=Vector3.Lerp(map.GetSimulationSurface(from),map.GetSimulationSurface(to),fraction);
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
