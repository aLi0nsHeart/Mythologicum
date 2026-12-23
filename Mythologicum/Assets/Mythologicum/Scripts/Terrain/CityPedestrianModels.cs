using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Mythologicum
{
    /// <summary>Instanced versions of the visitor catalog's actual models and walk poses.
    /// Only preparation uses a temporary rig. There are no per-pedestrian scene objects or Animators.</summary>
    public sealed class CityPedestrianModels:IDisposable
    {
        private const int PoseCount=8,MaximumCachedModels=8;
        private sealed class Part
        {
            internal Mesh mesh,sourceMesh;
            internal Material[] materials;
        }
        private sealed class Model
        {
            internal GameObject source;
            internal readonly List<Part> parts=new List<Part>();
            internal int references,lastUse;
            internal bool animated;
        }
        private sealed class Group
        {
            internal Model model;
            internal readonly Matrix4x4[] matrices=new Matrix4x4[128];
            internal readonly Vector4[] phases=new Vector4[128];
            internal readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();
            internal int count;
        }
        private static readonly Dictionary<GameObject,Model> cache=new Dictionary<GameObject,Model>();
        private static int cacheClock;
        private readonly List<Group> groups=new List<Group>();
        private readonly List<GameObject> sources=new List<GameObject>();
        private readonly PeopleDefinition catalog;
        private readonly int limit;
        private bool prepared,disposed;
        public IReadOnlyList<GameObject> Sources=>sources;
        public int Count=>groups.Count;
        public int MaximumDrawCalls {get{int n=0;foreach(var group in groups)foreach(var part in group.model.parts)n+=part.materials.Length;return n;}}
        public int AnimatedModels {get{int n=0;foreach(var group in groups)if(group.model.animated)n++;return n;}}
        public CityPedestrianModels(PeopleDefinition catalog,int limit){this.catalog=catalog;this.limit=Mathf.Clamp(limit,1,8);}
        public IEnumerator Prepare()
        {
            if(prepared||disposed)yield break;
            var template=Resources.Load<Material>("Terrain/CityPeopleMaterial");
            var shader=template!=null?template.shader:Resources.Load<Shader>("Terrain/CityPeople");
            if(catalog!=null&&shader!=null&&shader.isSupported) {
                var pool=catalog.adultVisitors;
                if(pool==null||pool.Length==0)pool=catalog.civilians;
                if(pool!=null)foreach(var prefab in pool) {
                    if(prefab==null||sources.Contains(prefab))continue;
                    if(!cache.TryGetValue(prefab,out var model)) {
                        model=Bake(prefab,shader,template);cache.Add(prefab,model);
                    }
                    if(model.parts.Count>0) {
                        model.references++;model.lastUse=++cacheClock;
                        groups.Add(new Group{model=model});sources.Add(prefab);
                    }
                    yield return null; // One source model per loading frame.
                    if(groups.Count>=limit)break;
                }
            }
            prepared=true;Prune();
        }
        public void PrepareImmediately(){var preparation=Prepare();while(preparation.MoveNext()){} }
        private static Model Bake(GameObject prefab,Shader shader,Material template)
        {
            var result=new Model{source=prefab};GameObject sampler=null;
            try {
                sampler=UnityEngine.Object.Instantiate(prefab);sampler.name="Temporary city walk sampling";
                sampler.hideFlags=HideFlags.HideAndDontSave;
                sampler.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);sampler.transform.localScale=Vector3.one;
                foreach(var collider in sampler.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                foreach(var renderer in sampler.GetComponentsInChildren<Renderer>(true))renderer.forceRenderingOff=true;
                var animator=sampler.GetComponentInChildren<Animator>();
                if(animator!=null){animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.Rebind();animator.Update(0);}
                bool walking=animator!=null&&animator.runtimeAnimatorController!=null&&animator.HasState(0,ActorAnimationHashes.For("walk_forward"));
                foreach(var skin in sampler.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                    if(skin.sharedMesh==null)continue;
                    var mesh=new Mesh{name=prefab.name+" cached city walk",indexFormat=IndexFormat.UInt32};
                    var poses=new Vector3[PoseCount][];var scratch=new Mesh();
                    try {
                        Bounds bounds=default;
                        for(int frame=0;frame<PoseCount;frame++) {
                            if(walking){animator.Play(ActorAnimationHashes.For("walk_forward"),0,frame/(float)PoseCount);animator.Update(0);}
                            skin.BakeMesh(frame==0?mesh:scratch);
                            var pose=(frame==0?mesh:scratch).vertices;
                            var toRoot=sampler.transform.worldToLocalMatrix*skin.transform.localToWorldMatrix;
                            for(int i=0;i<pose.Length;i++) {
                                pose[i]=toRoot.MultiplyPoint3x4(pose[i]);
                                if(frame==0&&i==0)bounds=new Bounds(pose[i],Vector3.zero);else bounds.Encapsulate(pose[i]);
                                if(frame>0&&!result.animated&&(pose[i]-poses[0][i]).sqrMagnitude>.000001f)result.animated=true;
                            }
                            poses[frame]=pose;
                        }
                        mesh.vertices=poses[0];for(int frame=1;frame<PoseCount;frame++)mesh.SetUVs(frame,new List<Vector3>(poses[frame]));
                        bounds.Expand(.1f);mesh.bounds=bounds;mesh.UploadMeshData(true);
                        var originals=skin.sharedMaterials;var materials=new Material[mesh.subMeshCount];
                        for(int submesh=0;submesh<materials.Length;submesh++) {
                            var original=submesh<originals.Length?originals[submesh]:null;
                            var material=template!=null?new Material(template):new Material(shader);
                            material.name=prefab.name+" shared city palette";material.enableInstancing=true;
                            string texture=original!=null&&original.HasProperty("_BaseMap")?"_BaseMap":"_MainTex";
                            if(original!=null&&original.HasProperty(texture)) {
                                material.SetTexture("_BaseMap",original.GetTexture(texture));
                                material.SetTextureScale("_BaseMap",original.GetTextureScale(texture));material.SetTextureOffset("_BaseMap",original.GetTextureOffset(texture));
                            }
                            if(original!=null&&original.HasProperty("_BaseColor"))material.SetColor("_BaseColor",original.GetColor("_BaseColor"));
                            materials[submesh]=material;
                        }
                        result.parts.Add(new Part{mesh=mesh,sourceMesh=skin.sharedMesh,materials=materials});
                    }
                    catch{UnityEngine.Object.Destroy(mesh);throw;}
                    finally{UnityEngine.Object.Destroy(scratch);}
                }
            }
            catch{Destroy(result);throw;}
            finally{if(sampler!=null){sampler.SetActive(false);UnityEngine.Object.Destroy(sampler);}}
            return result;
        }
        public void SetPeople(Matrix4x4[] matrices,Vector4[] phases,int[] appearance,int count)
        {
            foreach(var group in groups)group.count=0;
            if(groups.Count==0)return;
            for(int i=0;i<count;i++) {
                var group=groups[appearance[i]%groups.Count];int n=group.count++;
                group.matrices[n]=matrices[i];group.phases[n]=phases[i];
            }
            foreach(var group in groups)if(group.count>0)group.properties.SetVectorArray("_Walk",group.phases);
        }
        public int Draw(Camera camera,float clock)
        {
            int calls=0;
            foreach(var group in groups)if(group.count>0) {
                group.properties.SetFloat("_CityClock",clock);
                foreach(var part in group.model.parts)for(int submesh=0;submesh<part.materials.Length;submesh++) {
                    Graphics.DrawMeshInstanced(part.mesh,submesh,part.materials[submesh],group.matrices,group.count,group.properties,ShadowCastingMode.Off,false,0,camera,LightProbeUsage.Off);calls++;
                }
            }
            return calls;
        }
        public void Dispose(){if(disposed)return;disposed=true;foreach(var group in groups)group.model.references--;groups.Clear();sources.Clear();Prune();}
        private static void Destroy(Model model){foreach(var part in model.parts){if(part.mesh!=null)UnityEngine.Object.Destroy(part.mesh);foreach(var material in part.materials)if(material!=null)UnityEngine.Object.Destroy(material);}}
        private static void Prune()
        {
            while(cache.Count>MaximumCachedModels) {
                GameObject key=null;Model oldest=null;
                foreach(var item in cache)if(item.Value.references==0&&(oldest==null||item.Value.lastUse<oldest.lastUse)){key=item.Key;oldest=item.Value;}
                if(oldest==null)break;cache.Remove(key);Destroy(oldest);
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetSession(){foreach(var model in cache.Values)Destroy(model);cache.Clear();cacheClock=0;}
    }
}
