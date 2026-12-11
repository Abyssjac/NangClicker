using UnityEngine;

namespace NangClicker.HexWave
{
    /// <summary>Presentation only. Never writes navigation, health or terrain state.</summary>
    [DefaultExecutionOrder(200)]
    public sealed class HexEnemyBounceVisual : MonoBehaviour
    {
        private Transform body,healthLabel;
        private Vector3 labelOrigin;
        private HexEnemyProperty data;
        private float worldY, speed, squash, lastLaunch=-100;
        private bool airborne, armed=true;
        private int rebounds;
        private Transform shadow;
        private Material shadowMaterial;
        public bool Airborne => airborne;
        public float VisualHeight => body!=null ? Mathf.Max(0,body.position.y-transform.position.y) : 0;

        public void Initialize(Transform visual, HexEnemyProperty property,Transform label)
        {
            body=visual;data=property;healthLabel=label;labelOrigin=label!=null?label.localPosition:Vector3.zero;
            var disc=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name="Ground shadow";disc.transform.SetParent(transform,false);
            var collider=disc.GetComponent<Collider>();collider.enabled=false;Destroy(collider);shadow=disc.transform;
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            shadowMaterial=new Material(shader);shadowMaterial.SetColor("_BaseColor",new Color(0.13f,0.15f,0.12f));
            disc.GetComponent<Renderer>().sharedMaterial=shadowMaterial;
        }
        public void ObserveWave(float height,float velocity)
        {
            if(data==null||!data.bounceEnabled||Time.timeScale<=0)return;
            float amplitude=Mathf.Abs(height);
            if(amplitude<data.bounceThreshold*0.3f)armed=true;
            if(!armed||amplitude<data.bounceThreshold||Time.time-lastLaunch<data.bounceInterval)return;
            armed=false;lastLaunch=Time.time;
            float rise=Mathf.Clamp(amplitude*data.bounceHeightGain+Mathf.Abs(velocity)*0.04f,0.18f,data.bounceMaxHeight);
            worldY=airborne?Mathf.Max(worldY,transform.position.y):transform.position.y;
            float ceiling=transform.position.y+data.bounceMaxHeight;
            speed=Mathf.Sqrt(2*data.bounceGravity*Mathf.Max(0,Mathf.Min(rise,ceiling-worldY)));
            airborne=true;rebounds=0;
        }
        private void LateUpdate()
        {
            if(body==null||data==null)return;
            // Keep the visual arc readable after editor stalls or low-frame-rate spikes.
            float dt=Mathf.Min(Time.deltaTime,0.05f);
            float ground=transform.position.y;
            if(airborne&&dt>0)
            {
                worldY+=speed*dt-0.5f*data.bounceGravity*dt*dt;
                speed-=data.bounceGravity*dt;
                if(worldY<=ground)
                {
                    worldY=ground;squash=1;
                    if(rebounds<2&&Mathf.Abs(speed)>1.2f){speed=Mathf.Abs(speed)*0.3f;rebounds++;}
                    else{speed=0;airborne=false;}
                }
            }
            float lift=airborne?Mathf.Max(0,worldY-ground):0;
            body.position=transform.position+Vector3.up*lift;
            if(healthLabel!=null)healthLabel.localPosition=labelOrigin+Vector3.up*lift/Mathf.Max(0.001f,transform.lossyScale.y);
            float stretch=airborne?Mathf.Clamp(speed*0.018f,-0.12f,0.2f):0;
            body.localScale=new Vector3(1+0.24f*squash-stretch*0.3f,1-0.3f*squash+stretch,1);
            squash=Mathf.MoveTowards(squash,0,dt*5);
            if(shadow!=null)
            {
                float inverse=1/Mathf.Max(0.001f,transform.lossyScale.y);
                float radius=data.visualSize*0.22f/(1+lift*0.25f);
                shadow.localPosition=Vector3.zero;
                shadow.localScale=new Vector3(radius,0.003f,radius*0.7f)*inverse;
            }
        }
        private void OnDestroy(){if(shadowMaterial!=null)Destroy(shadowMaterial);}
    }
}
