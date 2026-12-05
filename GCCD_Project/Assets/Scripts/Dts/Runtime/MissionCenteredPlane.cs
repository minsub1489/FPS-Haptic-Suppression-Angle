using UnityEngine;
using UnityEngine.Rendering;
namespace GCCD.Dts
{
    public sealed partial class MissionDemo
    {
        public bool IsControlledArena=>IsMainExperiment;
        static readonly Vector3 ArenaCenter=new Vector3(0,1.77f,0);
        void BuildCenteredPlane()
        {
            world.name="GCCD · CENTERED EXPERIMENT ONLY";
            level=new GameObject("Empty experiment plane");level.transform.SetParent(world.transform);
            RenderSettings.skybox=null;RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.75f,.75f,.75f);RenderSettings.ambientIntensity=1;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.18f,.20f,.22f);cam.farClipPlane=200;
            Box("Neutral experiment floor",new Vector3(0,-.25f,0),new Vector3(500,.5f,500),Mat("Neutral matte",new Color(.32f,.34f,.36f),0,.1f));
            var light=new GameObject("Uniform experiment light").AddComponent<Light>();light.transform.SetParent(level.transform);light.type=LightType.Directional;light.intensity=1;light.transform.rotation=Quaternion.Euler(50,0,0);
        }
    }
}
