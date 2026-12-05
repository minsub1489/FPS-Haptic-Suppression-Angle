using UnityEngine;
using UnityEngine.Rendering;

namespace GCCD.Dts
{
    public sealed partial class MissionDemo
    {
        void BuildSurvivalArena()
        {
            world.name = "GCCD · QUARANTINE FREIGHT YARD";
            level = new GameObject("Abandoned quarantine yard");
            level.transform.SetParent(world.transform, false);
            enhancedScenery = level;

            var sky = new Material(Pbr("sky")) { name = "Quarantine yard · overcast sky" };
            sky.SetFloat("_Exposure", .77f);
            sky.SetColor("_Tint", new Color(.46f,.48f,.49f));
            ownedVisuals.Add(sky);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.48f,.53f,.56f);
            RenderSettings.ambientEquatorColor = new Color(.32f,.35f,.37f);
            RenderSettings.ambientGroundColor = new Color(.19f,.17f,.15f);
            RenderSettings.ambientIntensity = .9f;
            RenderSettings.reflectionIntensity = .45f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.40f,.43f,.46f);
            RenderSettings.fogStartDistance = 39;
            RenderSettings.fogEndDistance = 128;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 170;
            cam.allowHDR = true;

            var sun = new GameObject("Low sun through the haze").AddComponent<Light>();
            sun.transform.SetParent(level.transform, false);
            sun.transform.rotation = Quaternion.Euler(29, -33, 0);
            sun.type = LightType.Directional;
            sun.color = new Color(1f,.87f,.71f);
            sun.intensity = 1.16f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .72f;

            var asphalt = SurvivalSurface("asphalt_02", new Color(.61f,.63f,.64f), .32f);
            var concrete = SurvivalSurface("concrete_floor_worn_001", new Color(.72f,.72f,.67f), .17f);
            var brick = SurvivalSurface("brick_wall_001", new Color(.75f,.65f,.59f), .12f);
            var plaster = SurvivalSurface("painted_plaster_wall", new Color(.61f,.61f,.57f), .14f);
            var steelFrame = Mat("Oxidized structure", new Color(.20f,.17f,.15f), .42f, .25f);
            var windowVoid = Mat("Dark warehouse interior", new Color(.045f,.052f,.055f), 0,.13f);
            var yellow = Mat("Faded quarantine paint", new Color(.69f,.48f,.24f), 0,.13f);
            var tar = Mat("Asphalt fissure and wet patches", new Color(.085f,.098f,.103f), .12f,.56f);
            var signal = SceneryEmission("Failing emergency light", new Color(1,.30f,.075f), 1.65f);

            // The only solid surface in the yard is the original y=0 floor.
            Box("Weathered asphalt floor", new Vector3(0,-.25f,0), new Vector3(270,.5f,270), asphalt);
            Box("Worn concrete staging apron", new Vector3(0,.002f,0), new Vector3(13,.004f,15), concrete, false);
            var random = new System.Random(1927);
            for (int corner=0; corner<4; corner++)
            {
                var facing = Quaternion.Euler(0,90*corner,0);
                for (int dash=0; dash<6; dash++)
                {
                    float offset = (dash-2.5f)*2.15f;
                    YardBox("Worn staging line",Vector3.zero,facing,new Vector3(offset,.012f,7.05f),new Vector3(1.04f,.006f,.12f),yellow);
                }
                // Low-profile pavement details never interrupt movement, rays or the stimulus positions.
                for(int i=0; i<5; i++)
                {
                    float x= 3.6f+(float)random.NextDouble()*12f, z=3f+(float)random.NextDouble()*16f;
                    var stain = YardBox("Road repair seam",Vector3.zero,facing,new Vector3(x,.008f,z),
                        new Vector3(.025f+(float)random.NextDouble()*.10f,.003f,1.1f+(float)random.NextDouble()*3.2f),tar);
                    stain.transform.Rotate(0, 15 + i*23, 0);
                }
            }

            float perimeter = Mathf.Max(34, (float)GameSettings.farRadius+7);
            for (int sector=0; sector<8; sector++)
            {
                var facing = Quaternion.Euler(0, sector * 45, 0);
                var origin = facing * (Vector3.forward * perimeter);
                bool checkpoint = sector % 2 == 0;
                float roof = checkpoint ? 7.6f : 9f + sector*.24f;
                YardBox("Concrete stem wall",origin,facing,new Vector3(checkpoint?0:-2,.61f,3.5f),
                    new Vector3(checkpoint?19:16,1.22f,1.05f),concrete);
                if (checkpoint)
                    BuildSurvivalCheckpoint(origin,facing,roof,sector,brick,concrete,steelFrame,windowVoid,yellow,signal);
                else
                    BuildSurvivalWarehouse(origin,facing,roof,sector,brick,plaster,steelFrame,windowVoid);

                for(int i=0; i<3; i++)
                {
                    float x = -8.6f+i*7.8f;
                    var barricade = origin + facing * new Vector3(x,0,-1f+(i%2)*1.2f);
                    RealModel("concrete_road_barrier",barricade,2.7f,Pbr("concrete_road_barrier"),false,facing*Quaternion.Euler(0,sector*11-15*i,0));
                    var crate = origin + facing * new Vector3(x+1.5f,0,2.1f+i*.3f);
                    RealModel(i%2==0?"barrel_03":"old_military_crate",crate,i==2?1.6f:1.1f,
                        Pbr(i%2==0?"barrel_03":"old_military_crate"),false,facing*Quaternion.Euler(i==2?78:0,21*i,0));
                }
                for (int rubble=0; rubble<7; rubble++)
                {
                    var local = new Vector3(-9f+(float)random.NextDouble()*18,.13f,1f+(float)random.NextDouble()*5);
                    var block = YardBox("Spalled masonry",origin,facing,local,
                        new Vector3(.35f+(float)random.NextDouble()*1.6f,.27f,.35f+(float)random.NextDouble()*.85f),rubble%3==0?brick:concrete);
                    block.transform.Rotate(9+rubble*3,41*rubble,17-rubble);
                }
                // Outlying factories add depth through the haze without encroaching on the arena.
                var skyline = facing*(Vector3.forward*(perimeter+26));
                for(int stack=0; stack<3; stack++)
                {
                    float height = 11 + (float)random.NextDouble()*14;
                    YardBox("Abandoned factory silhouette",skyline,facing,new Vector3(-17+stack*15,height/2,5+stack*2),
                        new Vector3(10+stack*3,height,9),stack==1?plaster:brick);
                }
                YardBox("Distant exhaust stack",skyline,facing,new Vector3(-17,17,7),new Vector3(2,34,2),concrete);
            }

            var batchables = level.GetComponentsInChildren<MeshFilter>();
            var objects = System.Array.ConvertAll(batchables, item => item.gameObject);
            if (objects.Length>0) StaticBatchingUtility.Combine(objects,level);
            DynamicGI.UpdateEnvironment();
        }

        void BuildSurvivalCheckpoint(Vector3 origin, Quaternion facing, float roof, int sector, Material brick, Material concrete,
            Material frame, Material recess, Material paint, Material signal)
        {
            for(int side=-1; side<=1; side+=2)
            {
                YardBox("Gatehouse masonry",origin,facing,new Vector3(side*7,roof*.47f,4.5f),new Vector3(6.1f,roof*.94f,5.2f),brick);
                YardBox("Gatehouse concrete lintel",origin,facing,new Vector3(side*7,5.7f,1.88f),new Vector3(6.25f,.39f,.35f),concrete);
                YardBox("Reinforced gate post",origin,facing,new Vector3(side*3.8f,3.1f,1.98f),new Vector3(.66f,6.2f,.84f),frame);
                YardBox("Warning beacon",origin,facing,new Vector3(side*3.8f,4.8f,1.45f),new Vector3(.24f,.16f,.14f),signal);
                for (int i=0; i<4; i++)
                    YardBox("Gatehouse boarded glazing",origin,facing,new Vector3(side*7.3f+(i-1.5f)*.70f,3.8f,1.878f),
                        new Vector3(.57f,1.29f,.08f),recess);
            }
            YardBox("Border checkpoint head beam",origin,facing,new Vector3(0,6.1f,1.9f),new Vector3(8.5f,.58f,.65f),frame);
            YardBox("Quarantine warning plate",origin,facing,new Vector3(0,5.56f,1.48f),new Vector3(7.8f,.9f,.10f),recess);
            ScenerySign(sector==0?"QUARANTINE / SECTOR 07":"CHECKPOINT / CLOSED",origin+facing*new Vector3(0,5.56f,1.412f),
                facing,.092f,new Color(.91f,.70f,.40f));
            for (int i=0; i<9; i++)
            {
                var brace = YardBox("Half-collapsed security grille",origin,facing,new Vector3(-3.16f+i*.36f,2.1f,3.27f),
                    new Vector3(.12f,4.2f,.12f),frame);
                brace.transform.Rotate(0,0, i<3 ? 0 : -7);
            }
            var crossbar = YardBox("Bent gate crossbar",origin,facing,new Vector3(-1.8f,2.12f,3.12f),new Vector3(3.7f,.20f,.12f),frame);
            crossbar.transform.Rotate(0,0,-8);
            for(int i=0; i<5; i++)
                YardBox("Faded warning stripe",origin,facing,new Vector3(-3.7f+i*1.8f,.014f,-2f),new Vector3(.31f,.009f,1.8f),paint)
                    .transform.Rotate(0,33,0);
        }

        void BuildSurvivalWarehouse(Vector3 origin, Quaternion facing, float roof, int sector, Material brick, Material plaster, Material frame, Material recess)
        {
            YardBox("Brick warehouse side wall",origin,facing,new Vector3(-9,roof/2,7.2f),new Vector3(.6f,roof,9.6f),brick);
            YardBox("Warehouse interior depth",origin,facing,new Vector3(0,roof*.43f,12),new Vector3(18,roof*.86f,.6f),recess);
            for(int bay=0; bay<5; bay++)
            {
                float x = -8.4f + bay * 4.1f;
                float height = roof * (bay>=3 ? .50f+bay*.055f : 1);
                YardBox("Exposed structural pier",origin,facing,new Vector3(x,height/2,3.8f),new Vector3(.94f,height,.9f),brick);
                YardBox("Chipped plaster parapet",origin,facing,new Vector3(x,2.5f,3.9f),new Vector3(3.2f,1.55f,.42f),plaster);
                if (bay>=4) continue;
                YardBox("Abandoned loading bay",origin,facing,new Vector3(x+.6f,1.35f,4.25f),new Vector3(3.08f,2.7f,.27f),recess);
                var rib = YardBox("Bent roof joist",origin,facing,new Vector3(x,roof-.55f,6.9f),new Vector3(.23f,.23f,7.2f),frame);
                rib.transform.Rotate(bay==3?12:0,4*bay,bay==2?-11:0);
                for(int slat=0;slat<5;slat++)
                    YardBox("Corroded loading shutter",origin,facing,new Vector3(x+.6f,2.66f-slat*.19f,4.08f),
                        new Vector3(3.04f,.14f,.12f),frame);
            }
            YardBox("Warehouse surviving roof span",origin,facing,new Vector3(-5.3f,roof,6.8f),new Vector3(7.4f,.32f,8.5f),brick);
            YardBox("Warehouse number plate",origin,facing,new Vector3(-4.3f,4.8f,3.25f),new Vector3(3.8f,.65f,.12f),recess);
            ScenerySign("FREIGHT  " + (sector+1),origin+facing*new Vector3(-4.3f,4.8f,3.17f),
                facing,.095f,new Color(.74f,.69f,.54f));
        }

        GameObject YardBox(string name, Vector3 origin, Quaternion facing, Vector3 local, Vector3 size, Material material)
        {
            var part = Box(name,origin+facing*local,size,material,false);
            part.transform.rotation = facing;
            return part;
        }

        Material SurvivalSurface(string asset, Color tint, float gloss)
        {
            var material = new Material(Pbr(asset)) { color=tint };
            material.SetFloat("_Glossiness",gloss);
            ownedVisuals.Add(material);
            return material;
        }
    }
}
