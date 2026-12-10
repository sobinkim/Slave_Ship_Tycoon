using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts.Boss.Kraken
{
    public sealed class KrakenSubmergedBody : MonoBehaviour
    {
        [SerializeField] private KrakenPartEnemy owner;
        [SerializeField] private Sprite torsoSprite;
        [SerializeField] private Material submergedMaterial;
        [SerializeField] private Vector2 torsoOffset = new Vector2(-.05f,-.06f);
        [SerializeField, Range(0f,1f)] private float opacity = .34f;
        private GameObject display;
        private SpriteRenderer torso;
        private MeshRenderer roots;
        private Mesh mesh;
        private readonly List<KrakenPartEnemy> limbs = new List<KrakenPartEnemy>();
        private MaterialPropertyBlock properties;
        private Vector3[] vertices;
        private Color[] colors;
        private float[] limbFade;
        private float fade, age;
        private const int Segments = 12;

        public void Bind(IReadOnlyList<KrakenPartEnemy> parts)
        {
            Release();
            if(torsoSprite==null || submergedMaterial==null) return;
            foreach(var part in parts) if(part!=owner) limbs.Add(part);
            display=new GameObject("KrakenSubmergedBodyDisplay");
            display.transform.SetParent(owner.transform.parent,false);
            display.transform.position=owner.transform.position;
            var group=display.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortingLayerID=owner.Presentation.SortingLayerId;group.sortingOrder=10;
            var skin=new GameObject("SubmergedMantle");skin.transform.SetParent(display.transform,false);
            skin.transform.localPosition=torsoOffset;
            torso=skin.AddComponent<SpriteRenderer>();torso.sprite=torsoSprite;
            torso.sharedMaterial=submergedMaterial;torso.sortingOrder=0;
            torso.sortingLayerID=group.sortingLayerID;
            var arms=new GameObject("ConnectedRoots");arms.transform.SetParent(display.transform,false);
            roots=arms.AddComponent<MeshRenderer>();roots.sharedMaterial=submergedMaterial;
            roots.sortingLayerID=group.sortingLayerID;roots.sortingOrder=1;
            roots.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;roots.receiveShadows=false;
            mesh=new Mesh {name="KrakenConnectedUnderwaterRoots"};
            arms.AddComponent<MeshFilter>().sharedMesh=mesh;
            vertices=new Vector3[limbs.Count*(Segments+1)*3];colors=new Color[vertices.Length];
            var uv=new Vector2[vertices.Length];var triangles=new int[limbs.Count*Segments*12];
            int ti=0;
            for(int l=0;l<limbs.Count;l++) for(int s=0;s<Segments;s++) for(int w=0;w<2;w++)
            {
                int v=l*(Segments+1)*3+s*3+w;
                triangles[ti++]=v;triangles[ti++]=v+3;triangles[ti++]=v+1;
                triangles[ti++]=v+1;triangles[ti++]=v+3;triangles[ti++]=v+4;
            }
            mesh.vertices=vertices;mesh.uv=uv;mesh.colors=colors;mesh.triangles=triangles;
            limbFade=new float[limbs.Count];for(int i=0;i<limbFade.Length;i++) limbFade[i]=1f;
            properties=new MaterialPropertyBlock();fade=age=0f;
            Tick(0f);
        }
        private void LateUpdate(){if(display!=null) Tick(Time.deltaTime);}
        private void Tick(float delta)
        {
            age+=delta;display.transform.position=owner.transform.position;
            fade=Mathf.MoveTowards(fade,!owner.IsDead && owner.Presentation.HasEmerged?opacity:0f,delta*.5f);
            // Keep the submerged mantle and the roots attached while the head braces for a strike.
            Vector3 headMotion = owner.Presentation.HeadAttackOffset * .55f;
            torso.transform.localPosition = (Vector3)torsoOffset + headMotion;
            torso.transform.localScale=Vector3.one*(1f+Mathf.Sin(age*.65f)*.012f);
            properties.SetColor("_SeaColor",owner.Presentation.SeaColor);
            properties.SetFloat("_Opacity",fade);properties.SetFloat("_Age",age);
            properties.SetTexture("_MainTex",torsoSprite.texture);torso.SetPropertyBlock(properties);
            properties.SetTexture("_MainTex",Texture2D.whiteTexture);
            properties.SetFloat("_Opacity",fade*1.5f);roots.SetPropertyBlock(properties);
            Vector3 start=new Vector3(-.2f,-.35f,0) + headMotion;
            for(int l=0;l<limbs.Count;l++)
            {
                var part=limbs[l];
                limbFade[l]=Mathf.MoveTowards(limbFade[l],part!=null && !part.IsDead?1f:0f,delta);
                Vector3 end=part!=null?part.transform.position-owner.transform.position+Vector3.down*.12f:start;
                Vector3 control=(start+end)*.5f+Vector3.down*.25f;
                for(int s=0;s<=Segments;s++)
                {
                    float t=s/(float)Segments;
                    Vector3 center=(1-t)*(1-t)*start+2*(1-t)*t*control+t*t*end;
                    Vector3 tangent=2*(1-t)*(control-start)+2*t*(end-control);
                    Vector3 normal=new Vector3(-tangent.y,tangent.x,0).normalized;
                    float width=Mathf.Lerp(.48f,.29f,t);
                    center.y+=Mathf.Sin(age*.8f-t*3f+l)*.018f*Mathf.Sin(t*Mathf.PI);
                    for(int w=0;w<3;w++)
                    {
                        int index=l*(Segments+1)*3+s*3+w;
                        vertices[index]=center+normal*(w-1)*width;
                        colors[index]=new Color(.32f,.12f,.3f,w==1?limbFade[l]*.85f:0f);
                    }
                }
            }
            mesh.vertices=vertices;mesh.colors=colors;mesh.RecalculateBounds();
        }
        private void OnDisable()=>Release();
        private void Release()
        {
            if(display!=null) Destroy(display);
            if(mesh!=null) Destroy(mesh);
            display=null;mesh=null;limbs.Clear();
        }
    }
}
