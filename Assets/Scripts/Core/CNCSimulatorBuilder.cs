using System.Collections.Generic;
using CorteLaserCNC.Audio;
using CorteLaserCNC.CADCAM;
using CorteLaserCNC.Database;
using CorteLaserCNC.Machine;
using CorteLaserCNC.Patterns.Facade;
using CorteLaserCNC.PhysicsEngine;
using CorteLaserCNC.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace CorteLaserCNC.Core
{
    // Construye programáticamente la máquina 3D, la fábrica y la interfaz HMI
    public static class CNCSimulatorBuilder
    {
        public const string RootObjectName = "Simulador_CorteLaser_CNC_Root";

        // Crea automáticamente la escena completa al iniciar el modo Play
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapOnPlay()
        {
            if (GameObject.Find(RootObjectName) == null)
            {
                BuildCompleteSimulatorInActiveScene();
            }
        }

        // Ensambla los subsistemas, la máquina 3D, las luces y el Canvas UI
        public static GameObject BuildCompleteSimulatorInActiveScene()
        {
            GameObject existing = GameObject.Find(RootObjectName);
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            VioreBrandAssetsGenerator.ClearCache();
            VioreBrandAssetsGenerator.GetOrCreateVidoretLogoTexture();
            VioreBrandAssetsGenerator.GetOrCreateVidoretLogoSprite();

            GameObject root = new GameObject(RootObjectName);

            GameObject coreSystemsObj = new GameObject("01_Sistemas_Core_CNC_Vidoret");
            coreSystemsObj.transform.SetParent(root.transform, false);

            CNCDatabaseManager dbManager = coreSystemsObj.AddComponent<CNCDatabaseManager>();
            CNCShapeGenerator shapeGenerator = coreSystemsObj.AddComponent<CNCShapeGenerator>();
            LaserPhysicsEngine physicsEngine = coreSystemsObj.AddComponent<LaserPhysicsEngine>();
            CNCAudioManager audioManager = coreSystemsObj.AddComponent<CNCAudioManager>();
            CNCMachineFacade machineFacade = coreSystemsObj.AddComponent<CNCMachineFacade>();

            Vector3 machineWorldOffset = new Vector3(-0.55f, 0f, 0.15f);

            GameObject factoryEnvRoot = new GameObject("02_Nave_Industrial_Disenos_Vidoret");
            factoryEnvRoot.transform.SetParent(root.transform, false);
            factoryEnvRoot.transform.position = machineWorldOffset;
            BuildMetallurgicalFactoryEnvironment(factoryEnvRoot.transform);

            GameObject machineRoot = new GameObject("03_Maquina_Laser_Fibra_3D_Vidoret");
            machineRoot.transform.SetParent(root.transform, false);
            machineRoot.transform.position = machineWorldOffset;

            BuildIndustrialMachine3D(
                machineRoot.transform,
                shapeGenerator,
                physicsEngine,
                out SheetMetalTexturePainter sheetPainter,
                out CNCKinematicsController kinematics,
                out Transform pivotCenter,
                out Transform nozzleTip);

            audioManager.KinematicsController = kinematics;
            audioManager.PhysicsEngine = physicsEngine;

            machineFacade.DatabaseSubsystem = dbManager;
            machineFacade.ShapeGeneratorSubsystem = shapeGenerator;
            machineFacade.PhysicsSubsystem = physicsEngine;
            machineFacade.SheetPainterSubsystem = sheetPainter;
            machineFacade.KinematicsSubsystem = kinematics;
            machineFacade.AudioSubsystem = audioManager;

            CNCIndustrialCameraController camController = ConfigureCameraAndFactoryLighting(root.transform, pivotCenter, nozzleTip);

            BuildRedesignedHMICanvas(
                root.transform,
                dbManager,
                shapeGenerator,
                physicsEngine,
                sheetPainter,
                kinematics,
                camController,
                audioManager);

            Debug.Log("[Diseños Vidoret CNC] Simulador actualizado: Rayo láser 1:1 alineado, Catálogo de 5 Formas, Visor SQL integrado y Rotulado 3D Corporativo.");
            return root;
        }

        // Construye el entorno de la nave industrial con piso, gabinete y estanterías
        private static void BuildMetallurgicalFactoryEnvironment(Transform envParent)
        {
            CreatePBRPart("Piso_Hormigon_Pulido_Industrial", PrimitiveType.Cube, envParent,
                new Vector3(0f, -0.58f, 0f), new Vector3(18.0f, 0.08f, 14.0f),
                VioreBrandAssetsGenerator.FactoryFloorConcrete, metallic: 0.20f, smoothness: 0.55f);

            GameObject safetyZone = new GameObject("Demarcacion_Zona_Segura_CNC");
            safetyZone.transform.SetParent(envParent, false);

            Color safetyYellow = new Color32(0xEA, 0xB3, 0x08, 0xFF);
            Color vidoretGreen = VioreBrandAssetsGenerator.VioreCorporateGreen;
            float zoneW = 5.8f;
            float zoneL = 4.2f;
            float yFloor = -0.538f;

            CreatePBRPart("Linea_Seguridad_Verde_Norte", PrimitiveType.Cube, safetyZone.transform,
                new Vector3(0f, yFloor, zoneL * 0.5f), new Vector3(zoneW, 0.005f, 0.07f), vidoretGreen, 0.3f, 0.5f, emissionColor: vidoretGreen * 0.35f);
            CreatePBRPart("Linea_Seguridad_Verde_Sur", PrimitiveType.Cube, safetyZone.transform,
                new Vector3(0f, yFloor, -zoneL * 0.5f), new Vector3(zoneW, 0.005f, 0.07f), vidoretGreen, 0.3f, 0.5f, emissionColor: vidoretGreen * 0.35f);
            CreatePBRPart("Linea_Seguridad_Verde_Oeste", PrimitiveType.Cube, safetyZone.transform,
                new Vector3(-zoneW * 0.5f, yFloor, 0f), new Vector3(0.07f, 0.005f, zoneL), vidoretGreen, 0.3f, 0.5f, emissionColor: vidoretGreen * 0.35f);
            CreatePBRPart("Linea_Seguridad_Verde_Este", PrimitiveType.Cube, safetyZone.transform,
                new Vector3(zoneW * 0.5f, yFloor, 0f), new Vector3(0.07f, 0.005f, zoneL), vidoretGreen, 0.3f, 0.5f, emissionColor: vidoretGreen * 0.35f);

            float innerW = 5.45f;
            float innerL = 3.85f;
            CreatePBRPart("Linea_Precaucion_Amarilla_Norte", PrimitiveType.Cube, safetyZone.transform,
                new Vector3(0f, yFloor, innerL * 0.5f), new Vector3(innerW, 0.005f, 0.05f), safetyYellow, 0.2f, 0.5f);
            CreatePBRPart("Linea_Precaucion_Amarilla_Sur", PrimitiveType.Cube, safetyZone.transform,
                new Vector3(0f, yFloor, -innerL * 0.5f), new Vector3(innerW, 0.005f, 0.05f), safetyYellow, 0.2f, 0.5f);
            CreatePBRPart("Linea_Precaucion_Amarilla_Oeste", PrimitiveType.Cube, safetyZone.transform,
                new Vector3(-innerW * 0.5f, yFloor, 0f), new Vector3(0.05f, 0.005f, innerL), safetyYellow, 0.2f, 0.5f);
            CreatePBRPart("Linea_Precaucion_Amarilla_Este", PrimitiveType.Cube, safetyZone.transform,
                new Vector3(innerW * 0.5f, yFloor, 0f), new Vector3(0.05f, 0.005f, innerL), safetyYellow, 0.2f, 0.5f);

            GameObject cabinetRoot = new GameObject("Gabinete_Control_Electrico_Vidoret");
            cabinetRoot.transform.SetParent(envParent, false);
            cabinetRoot.transform.localPosition = new Vector3(3.35f, -0.02f, 0.45f);

            CreatePBRPart("Cuerpo_Gabinete_Grafito", PrimitiveType.Cube, cabinetRoot.transform,
                new Vector3(0f, 0f, 0f), new Vector3(0.75f, 1.04f, 0.95f),
                VioreBrandAssetsGenerator.GraphiteBlack, metallic: 0.70f, smoothness: 0.40f);
            CreatePBRPart("Puerta_Acero_Cepillado", PrimitiveType.Cube, cabinetRoot.transform,
                new Vector3(-0.38f, 0.02f, 0f), new Vector3(0.02f, 0.92f, 0.84f),
                VioreBrandAssetsGenerator.BrushedSteelDark, metallic: 0.85f, smoothness: 0.60f);
            CreatePBRPart("Franja_LED_Verde_Gabinete", PrimitiveType.Cube, cabinetRoot.transform,
                new Vector3(-0.39f, 0.45f, 0f), new Vector3(0.015f, 0.035f, 0.82f),
                vidoretGreen, metallic: 0.5f, smoothness: 0.8f, emissionColor: VioreBrandAssetsGenerator.VioreNeonGreen * 1.4f);

            CreatePBRPart("Mastil_Baliza_Andon", PrimitiveType.Cylinder, cabinetRoot.transform,
                new Vector3(0f, 0.62f, -0.32f), new Vector3(0.035f, 0.12f, 0.035f),
                VioreBrandAssetsGenerator.GalvanizedSteelLight, 0.85f, 0.6f);
            CreatePBRPart("Luz_Andon_Verde_Online", PrimitiveType.Cylinder, cabinetRoot.transform,
                new Vector3(0f, 0.76f, -0.32f), new Vector3(0.075f, 0.06f, 0.075f),
                VioreBrandAssetsGenerator.VioreNeonGreen, 0.2f, 0.9f, emissionColor: VioreBrandAssetsGenerator.VioreNeonGreen * 2.2f);

            CreateOfficialLogoDecalQuad("Decal_Gabinete_Frontal_LogoVidoret", cabinetRoot.transform,
                new Vector3(0f, 0.15f, -0.482f), Quaternion.Euler(0f, 0f, 0f), new Vector3(0.46f, 0.46f, 1f));
            CreateOfficialLogoDecalQuad("Decal_Gabinete_Lateral_LogoVidoret", cabinetRoot.transform,
                new Vector3(-0.395f, 0.15f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.46f, 0.46f, 1f));

            BuildSheetMetalStorageRack(envParent, "Rack_Chapas_Fondo_Izquierdo", new Vector3(-1.9f, -0.10f, 2.75f));
            BuildSheetMetalStorageRack(envParent, "Rack_Chapas_Fondo_Derecho", new Vector3(2.1f, -0.10f, 2.75f));
        }

        // Construye una estantería metálica con lotes de chapas apiladas
        private static void BuildSheetMetalStorageRack(Transform parent, string name, Vector3 localPos)
        {
            GameObject rack = new GameObject(name);
            rack.transform.SetParent(parent, false);
            rack.transform.localPosition = localPos;

            float rackW = 2.8f;
            float rackH = 0.88f;
            float rackD = 1.15f;

            Vector3[] posts =
            {
                new Vector3(-rackW * 0.48f, 0f, -rackD * 0.45f),
                new Vector3( rackW * 0.48f, 0f, -rackD * 0.45f),
                new Vector3(-rackW * 0.48f, 0f,  rackD * 0.45f),
                new Vector3( rackW * 0.48f, 0f,  rackD * 0.45f)
            };

            for (int i = 0; i < posts.Length; i++)
            {
                CreatePBRPart($"Columna_Rack_{i + 1}", PrimitiveType.Cube, rack.transform,
                    posts[i], new Vector3(0.08f, rackH, 0.08f),
                    VioreBrandAssetsGenerator.GraphiteBlack, 0.70f, 0.40f);
            }

            float[] levelsY = { -0.32f, -0.04f, 0.24f };
            Color[] sheetColors =
            {
                VioreBrandAssetsGenerator.BrushedSteelDark,
                VioreBrandAssetsGenerator.GalvanizedSteelLight,
                new Color32(0xB4, 0xBC, 0xC8, 0xFF)
            };

            for (int lvl = 0; lvl < levelsY.Length; lvl++)
            {
                float y = levelsY[lvl];
                CreatePBRPart($"Viga_Frontal_N{lvl + 1}", PrimitiveType.Cube, rack.transform,
                    new Vector3(0f, y, -rackD * 0.45f), new Vector3(rackW, 0.045f, 0.05f),
                    VioreBrandAssetsGenerator.VioreCorporateGreen, 0.60f, 0.50f);
                CreatePBRPart($"Viga_Trasera_N{lvl + 1}", PrimitiveType.Cube, rack.transform,
                    new Vector3(0f, y, rackD * 0.45f), new Vector3(rackW, 0.045f, 0.05f),
                    VioreBrandAssetsGenerator.VioreCorporateGreen, 0.60f, 0.50f);

                CreatePBRPart($"Lote_Chapas_Apiladas_N{lvl + 1}", PrimitiveType.Cube, rack.transform,
                    new Vector3(0f, y + 0.055f, 0f), new Vector3(rackW * 0.88f, 0.055f, rackD * 0.82f),
                    sheetColors[lvl], metallic: 0.85f, smoothness: 0.60f);
            }
        }

        // Construye la máquina láser 3D con bancada, puente X, cabezal Y y placas
        private static void BuildIndustrialMachine3D(
            Transform parent,
            CNCShapeGenerator shapeGen,
            LaserPhysicsEngine physicsEngine,
            out SheetMetalTexturePainter sheetPainter,
            out CNCKinematicsController kinematics,
            out Transform sheetCenterPivot,
            out Transform nozzleTip)
        {
            float bedWidth = 4.2f;
            float bedLength = 2.8f;

            GameObject pivotObj = new GameObject("Pivot_Centro_Bancada");
            pivotObj.transform.SetParent(parent, false);
            pivotObj.transform.localPosition = Vector3.zero;
            sheetCenterPivot = pivotObj.transform;

            GameObject bedFrame = new GameObject("Bancada_Industrial_CNC_Vidoret");
            bedFrame.transform.SetParent(parent, false);

            GameObject chasisIzq = CreatePBRPart("Chasis_Lateral_Izquierdo", PrimitiveType.Cube, bedFrame.transform,
                new Vector3(-bedWidth * 0.55f, -0.18f, 0f), new Vector3(0.24f, 0.44f, bedLength * 1.18f),
                VioreBrandAssetsGenerator.GraphiteBlack, metallic: 0.70f, smoothness: 0.40f);

            GameObject chasisDer = CreatePBRPart("Chasis_Lateral_Derecho", PrimitiveType.Cube, bedFrame.transform,
                new Vector3(bedWidth * 0.55f, -0.18f, 0f), new Vector3(0.24f, 0.44f, bedLength * 1.18f),
                VioreBrandAssetsGenerator.GraphiteBlack, metallic: 0.70f, smoothness: 0.40f);

            CreatePBRPart("Chasis_Trasero", PrimitiveType.Cube, bedFrame.transform,
                new Vector3(0f, -0.18f, bedLength * 0.56f), new Vector3(bedWidth * 1.15f, 0.42f, 0.20f),
                VioreBrandAssetsGenerator.GraphiteBlack, metallic: 0.70f, smoothness: 0.40f);

            GameObject chasisFrontal = CreatePBRPart("Chasis_Frontal", PrimitiveType.Cube, bedFrame.transform,
                new Vector3(0f, -0.18f, -bedLength * 0.56f), new Vector3(bedWidth * 1.15f, 0.42f, 0.20f),
                VioreBrandAssetsGenerator.GraphiteBlack, metallic: 0.70f, smoothness: 0.40f);

            CreatePBRPart("Tolva_Inferior_Recoleccion_Escoria", PrimitiveType.Cube, bedFrame.transform,
                new Vector3(0f, -0.42f, 0f), new Vector3(bedWidth * 1.08f, 0.05f, bedLength * 1.08f),
                VioreBrandAssetsGenerator.GraphiteBlack, metallic: 0.70f, smoothness: 0.40f);

            CreatePBRPart("Guia_Lineal_Acero_Norte", PrimitiveType.Cube, bedFrame.transform,
                new Vector3(0f, 0.055f, bedLength * 0.55f), new Vector3(bedWidth * 1.10f, 0.035f, 0.07f),
                VioreBrandAssetsGenerator.GalvanizedSteelLight, metallic: 0.85f, smoothness: 0.60f);

            CreatePBRPart("Guia_Lineal_Acero_Sur", PrimitiveType.Cube, bedFrame.transform,
                new Vector3(0f, 0.055f, -bedLength * 0.55f), new Vector3(bedWidth * 1.10f, 0.035f, 0.07f),
                VioreBrandAssetsGenerator.GalvanizedSteelLight, metallic: 0.85f, smoothness: 0.60f);

            CreatePBRPart("Franja_Seguridad_Verde_Bancada_Frontal", PrimitiveType.Cube, bedFrame.transform,
                new Vector3(0f, -0.02f, -bedLength * 0.598f), new Vector3(bedWidth * 1.12f, 0.028f, 0.01f),
                VioreBrandAssetsGenerator.VioreCorporateGreen, 0.5f, 0.7f,
                emissionColor: VioreBrandAssetsGenerator.VioreNeonGreen * 1.1f);

            AttachFlushChassisNameplateQuad(
                "Placa_3D_Bancada_Frontal_DisenosVidoret",
                chasisFrontal.GetComponent<MeshRenderer>(),
                faceNormalWorld: Vector3.back,
                plateWidthWorld: 1.95f,
                plateHeightWorld: 0.25f);

            AttachFlushChassisNameplateQuad(
                "Placa_3D_Bancada_LateralIzq_DisenosVidoret",
                chasisIzq.GetComponent<MeshRenderer>(),
                faceNormalWorld: Vector3.left,
                plateWidthWorld: 1.75f,
                plateHeightWorld: 0.24f);

            AttachFlushChassisNameplateQuad(
                "Placa_3D_Bancada_LateralDer_DisenosVidoret",
                chasisDer.GetComponent<MeshRenderer>(),
                faceNormalWorld: Vector3.right,
                plateWidthWorld: 1.75f,
                plateHeightWorld: 0.24f);

            GameObject slatsGroup = new GameObject("Cama_Rejillas_Dentadas_SlatBed");
            slatsGroup.transform.SetParent(bedFrame.transform, false);

            Mesh serratedMesh = VioreBrandAssetsGenerator.GetOrCreateSerratedSlatMesh(
                lengthZ: bedLength * 0.98f,
                baseHeightY: 0.075f,
                toothHeightY: 0.042f,
                thicknessX: 0.016f,
                teethCount: 30);

            Material slatMaterial = CreateCompatibleMaterial(
                "Mat_Cuchilla_Dentada_Acero_Vidoret",
                VioreBrandAssetsGenerator.BrushedSteelDark,
                metallic: 0.85f,
                smoothness: 0.60f);

            int slatCount = 16;
            for (int i = 0; i < slatCount; i++)
            {
                float t = (float)i / (slatCount - 1);
                float xPos = Mathf.Lerp(-bedWidth * 0.48f, bedWidth * 0.48f, t);

                GameObject slatObj = new GameObject($"Cuchilla_Dentada_Slat_{i + 1:00}");
                slatObj.transform.SetParent(slatsGroup.transform, false);
                slatObj.transform.localPosition = new Vector3(xPos, -0.055f, 0f);

                MeshFilter mf = slatObj.AddComponent<MeshFilter>();
                mf.sharedMesh = serratedMesh;
                MeshRenderer mr = slatObj.AddComponent<MeshRenderer>();
                mr.sharedMaterial = slatMaterial;
            }

            GameObject sheetObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sheetObj.name = "Chapa_Metalica";
            sheetObj.transform.SetParent(parent, false);
            sheetObj.transform.localPosition = Vector3.zero;
            sheetObj.transform.localScale = new Vector3(bedWidth, 0.045f, bedLength);

            VioreBrandAssetsGenerator.EnsureAlignedTopSurfaceCubeMesh(sheetObj.GetComponent<MeshFilter>());

            MeshRenderer sheetRenderer = sheetObj.GetComponent<MeshRenderer>();
            Material sheetMat = CreateCompatibleMaterial("Mat_Chapa_Dinamica_Vidoret", Color.white, metallic: 0.85f, smoothness: 0.60f);
            sheetRenderer.sharedMaterial = sheetMat;

            sheetPainter = sheetObj.AddComponent<SheetMetalTexturePainter>();
            sheetPainter.SheetMeshRenderer = sheetRenderer;
            sheetPainter.SheetTransform = sheetObj.transform;
            sheetPainter.SheetCollider = sheetObj.GetComponent<Collider>();
            sheetPainter.SheetWidthMm = shapeGen.SheetWidthMm;
            sheetPainter.SheetHeightMm = shapeGen.SheetHeightMm;

            GameObject puenteX = new GameObject("Puente_EjeX");
            puenteX.transform.SetParent(parent, false);
            puenteX.transform.localPosition = new Vector3(0f, 0.36f, 0f);

            GameObject vigaPuenteX = CreatePBRPart("Carcasa_Viga_PuenteX_Grafito", PrimitiveType.Cube, puenteX.transform,
                new Vector3(0f, 0.16f, 0f), new Vector3(0.26f, 0.22f, bedLength * 1.18f),
                VioreBrandAssetsGenerator.GraphiteBlack, metallic: 0.70f, smoothness: 0.40f);

            CreatePBRPart("Fuelle_Guia_Lineal_EjeY", PrimitiveType.Cube, puenteX.transform,
                new Vector3(0.135f, 0.14f, 0f), new Vector3(0.03f, 0.13f, bedLength * 1.06f),
                VioreBrandAssetsGenerator.BrushedSteelDark, metallic: 0.85f, smoothness: 0.60f);

            CreatePBRPart("Franja_Seguridad_Verde_Puente_Superior", PrimitiveType.Cube, puenteX.transform,
                new Vector3(0f, 0.275f, 0f), new Vector3(0.268f, 0.022f, bedLength * 1.18f),
                VioreBrandAssetsGenerator.VioreCorporateGreen, 0.6f, 0.8f,
                emissionColor: VioreBrandAssetsGenerator.VioreNeonGreen * 1.35f);

            CreatePBRPart("Franja_Seguridad_Verde_Puente_Inferior", PrimitiveType.Cube, puenteX.transform,
                new Vector3(0f, 0.048f, 0f), new Vector3(0.268f, 0.018f, bedLength * 1.18f),
                VioreBrandAssetsGenerator.VioreCorporateGreen, 0.6f, 0.8f,
                emissionColor: VioreBrandAssetsGenerator.VioreCorporateGreen * 0.9f);

            GameObject carroNorte = CreatePBRPart("Carro_Lateral_Norte_Grafito", PrimitiveType.Cube, puenteX.transform,
                new Vector3(0f, -0.04f, bedLength * 0.56f), new Vector3(0.46f, 0.30f, 0.24f),
                VioreBrandAssetsGenerator.GraphiteBlack, metallic: 0.70f, smoothness: 0.40f);

            GameObject carroSur = CreatePBRPart("Carro_Lateral_Sur_Grafito", PrimitiveType.Cube, puenteX.transform,
                new Vector3(0f, -0.04f, -bedLength * 0.56f), new Vector3(0.46f, 0.30f, 0.24f),
                VioreBrandAssetsGenerator.GraphiteBlack, metallic: 0.70f, smoothness: 0.40f);

            CreateOfficialLogoDecalQuad("Decal_PuenteX_LateralSur_LogoVidoret", carroSur.transform,
                new Vector3(0f, 0f, -0.508f), Quaternion.Euler(0f, 0f, 0f), new Vector3(0.48f, 0.72f, 1f));

            CreateOfficialLogoDecalQuad("Decal_PuenteX_LateralNorte_LogoVidoret", carroNorte.transform,
                new Vector3(0f, 0f, 0.508f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.48f, 0.72f, 1f));

            AttachFlushChassisNameplateQuad(
                "Placa_3D_PuenteX_VigaOeste_DisenosVidoret",
                vigaPuenteX.GetComponent<MeshRenderer>(),
                faceNormalWorld: Vector3.left,
                plateWidthWorld: 1.70f,
                plateHeightWorld: 0.17f);

            AttachFlushChassisNameplateQuad(
                "Placa_3D_PuenteX_VigaEste_DisenosVidoret",
                vigaPuenteX.GetComponent<MeshRenderer>(),
                faceNormalWorld: Vector3.right,
                plateWidthWorld: 1.70f,
                plateHeightWorld: 0.17f);

            GameObject cabezalY = new GameObject("Cabezal_EjeY");
            cabezalY.transform.SetParent(parent, false);
            cabezalY.transform.localPosition = new Vector3(0f, 0.34f, 0f);

            CreatePBRPart("Carcasa_Cabezal_Grafito", PrimitiveType.Cube, cabezalY.transform,
                new Vector3(0f, 0.15f, 0f), new Vector3(0.24f, 0.36f, 0.24f),
                VioreBrandAssetsGenerator.GraphiteBlack, metallic: 0.70f, smoothness: 0.40f);

            CreatePBRPart("Marco_Optico_Acero_Vidoret", PrimitiveType.Cube, cabezalY.transform,
                new Vector3(0f, 0.15f, -0.118f), new Vector3(0.22f, 0.33f, 0.015f),
                VioreBrandAssetsGenerator.GraphiteBlack, metallic: 0.75f, smoothness: 0.50f);

            CreatePBRPart("Colimador_Fibra_Verde_HDR", PrimitiveType.Cylinder, cabezalY.transform,
                new Vector3(0f, 0.39f, 0f), new Vector3(0.13f, 0.11f, 0.13f),
                VioreBrandAssetsGenerator.VioreCorporateGreen, metallic: 0.65f, smoothness: 0.70f,
                emissionColor: VioreBrandAssetsGenerator.VioreNeonGreen * 0.85f);

            CreatePBRPart("Fuelle_Inferior_Acero_Cabezal", PrimitiveType.Cylinder, cabezalY.transform,
                new Vector3(0f, -0.04f, 0f), new Vector3(0.11f, 0.05f, 0.11f),
                VioreBrandAssetsGenerator.GalvanizedSteelLight, metallic: 0.85f, smoothness: 0.60f);

            CreatePBRPart("Boquilla_Conica_Corte", PrimitiveType.Cylinder, cabezalY.transform,
                new Vector3(0f, -0.11f, 0f), new Vector3(0.065f, 0.065f, 0.065f),
                VioreBrandAssetsGenerator.BrushedSteelDark, metallic: 0.85f, smoothness: 0.65f);

            CreateOfficialLogoDecalQuad("Decal_CabezalY_Frontal_LogoVidoret", cabezalY.transform,
                new Vector3(0f, 0.16f, -0.130f), Quaternion.Euler(0f, 0f, 0f), new Vector3(0.19f, 0.19f, 1f));

            CreateOfficialLogoDecalQuad("Decal_CabezalY_Lateral_LogoVidoret", cabezalY.transform,
                new Vector3(-0.125f, 0.16f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.19f, 0.19f, 1f));

            GameObject tipObj = new GameObject("Boquilla_LaserTip");
            tipObj.transform.SetParent(cabezalY.transform, false);
            tipObj.transform.localPosition = new Vector3(0f, -0.175f, 0f);
            nozzleTip = tipObj.transform;

            GameObject beamObj = new GameObject("Rayo_Laser_Renderer");
            beamObj.transform.SetParent(parent, false);
            LineRenderer beamLr = beamObj.AddComponent<LineRenderer>();
            beamLr.useWorldSpace = true;
            beamLr.positionCount = 2;
            beamLr.startWidth = 0.024f;
            beamLr.endWidth = 0.014f;
            beamLr.sharedMaterial = CreateUnlitParticleMaterial(VioreBrandAssetsGenerator.VioreNeonGreen);
            beamLr.enabled = false;
            physicsEngine.LaserBeamRenderer = beamLr;

            GameObject spotLightObj = new GameObject("Luz_Incandescencia_Foco");
            spotLightObj.transform.SetParent(parent, false);
            Light focusLight = spotLightObj.AddComponent<Light>();
            focusLight.type = LightType.Point;
            focusLight.range = 1.8f;
            focusLight.intensity = 3.8f;
            focusLight.enabled = false;
            physicsEngine.LaserSpotLight = focusLight;

            physicsEngine.TopBounceSparksParticles = CreateSparksParticleSystem(
                "PS_Chispas_Rebote_Superior_SinPerforacion", parent, upwardBounce: true, overburnMode: false);

            physicsEngine.BottomPenetrationParticles = CreateSparksParticleSystem(
                "PS_Chispas_Penetracion_Inferior_Optimo", parent, upwardBounce: false, overburnMode: false);

            physicsEngine.SlagOverburnParticles = CreateSparksParticleSystem(
                "PS_Escoria_Incandescente_Sobrequemado", parent, upwardBounce: true, overburnMode: true);

            GameObject g00PreviewObj = new GameObject("G00_RapidPreview_LineRenderer");
            g00PreviewObj.transform.SetParent(parent, false);
            LineRenderer g00Lr = g00PreviewObj.AddComponent<LineRenderer>();
            g00Lr.useWorldSpace = true;
            g00Lr.startWidth = 0.011f;
            g00Lr.endWidth = 0.011f;
            Color g00Green = new Color(0.16f, 0.82f, 0.18f, 0.65f);
            g00Lr.sharedMaterial = CreateUnlitParticleMaterial(g00Green);
            g00Lr.startColor = g00Green;
            g00Lr.endColor = g00Green;

            kinematics = parent.gameObject.AddComponent<CNCKinematicsController>();
            kinematics.Puente_EjeX = puenteX.transform;
            kinematics.Cabezal_EjeY = cabezalY.transform;
            kinematics.Boquilla_LaserTip = nozzleTip;
            kinematics.ShapeGenerator = shapeGen;
            kinematics.PhysicsEngine = physicsEngine;
            kinematics.SheetPainter = sheetPainter;
            kinematics.G00RapidPreviewRenderer = g00Lr;
        }

        // Adhiere una placa metálica 3D a 2 mm de la cara del chasis
        private static GameObject AttachFlushChassisNameplateQuad(
            string name,
            MeshRenderer targetChassisRenderer,
            Vector3 faceNormalWorld,
            float plateWidthWorld,
            float plateHeightWorld)
        {
            if (targetChassisRenderer == null) return null;

            faceNormalWorld = faceNormalWorld.normalized;
            Bounds bounds = targetChassisRenderer.bounds;

            Vector3 faceSurfaceWorld = bounds.center
                + Vector3.Scale(bounds.extents, faceNormalWorld)
                + (faceNormalWorld * 0.002f);

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.DestroyImmediate(quad.GetComponent<Collider>());

            quad.transform.position = faceSurfaceWorld;
            quad.transform.rotation = Quaternion.LookRotation(-faceNormalWorld, Vector3.up);
            quad.transform.localScale = new Vector3(plateWidthWorld, plateHeightWorld, 1f);

            quad.transform.SetParent(targetChassisRenderer.transform, worldPositionStays: true);

            Texture2D nameplateTex = VioreBrandAssetsGenerator.GetOrCreateFlushChassisNameplateTexture();
            MeshRenderer mr = quad.GetComponent<MeshRenderer>();

            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");

            Material mat = new Material(sh)
            {
                name = "Mat_" + name,
                mainTexture = nameplateTex
            };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", nameplateTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.72f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.55f);

            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return quad;
        }

        private static GameObject CreateOfficialLogoDecalQuad(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = localPos;
            quad.transform.localRotation = localRot;
            quad.transform.localScale = localScale;

            Texture2D officialLogoTex = VioreBrandAssetsGenerator.GetOrCreateVidoretLogoTexture();
            MeshRenderer mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = CreateOfficialTransparentLogoMaterial("Mat_" + name, officialLogoTex);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return quad;
        }

        private static ParticleSystem CreateSparksParticleSystem(string name, Transform parent, bool upwardBounce, bool overburnMode)
        {
            GameObject psObj = new GameObject(name);
            psObj.transform.SetParent(parent, false);
            psObj.transform.localRotation = Quaternion.Euler(upwardBounce ? -90f : 90f, 0f, 0f);

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1.0f;
            main.startLifetime = overburnMode ? new ParticleSystem.MinMaxCurve(0.25f, 0.55f) : new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startSpeed = overburnMode ? new ParticleSystem.MinMaxCurve(1.4f, 3.8f) : new ParticleSystem.MinMaxCurve(2.5f, 5.2f);
            main.startSize = overburnMode ? new ParticleSystem.MinMaxCurve(0.025f, 0.055f) : new ParticleSystem.MinMaxCurve(0.015f, 0.032f);
            main.gravityModifier = 1.8f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            if (overburnMode)
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.25f, 0.05f), new Color(1f, 0.65f, 0.1f));
            else if (upwardBounce)
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.35f), new Color(1f, 0.55f, 0.15f));
            else
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.25f, 1f, 0.45f), new Color(1f, 0.90f, 0.45f));

            var emission = ps.emission;
            emission.rateOverTime = overburnMode ? 160f : 110f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = overburnMode ? 52f : (upwardBounce ? 38f : 18f);
            shape.radius = 0.02f;

            var psRenderer = psObj.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            psRenderer.lengthScale = 2.4f;
            psRenderer.sharedMaterial = CreateUnlitParticleMaterial(Color.white);

            return ps;
        }

        // Configura la cámara principal, la iluminación de la fábrica y los reflejos
        private static CNCIndustrialCameraController ConfigureCameraAndFactoryLighting(Transform root, Transform pivotCenter, Transform nozzleTip)
        {
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                mainCam = camObj.AddComponent<Camera>();
            }

            if (mainCam.GetComponent<AudioListener>() == null && Object.FindFirstObjectByType<AudioListener>() == null)
            {
                mainCam.gameObject.AddComponent<AudioListener>();
            }

            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color32(0x10, 0x13, 0x17, 0xFF);
            mainCam.nearClipPlane = 0.05f;
            mainCam.farClipPlane = 100f;

            CNCIndustrialCameraController camCtrl = mainCam.GetComponent<CNCIndustrialCameraController>();
            if (camCtrl == null)
            {
                camCtrl = mainCam.gameObject.AddComponent<CNCIndustrialCameraController>();
            }
            camCtrl.TargetPivot = pivotCenter;
            camCtrl.NozzleFollowTarget = nozzleTip;

            Light existingDir = Object.FindFirstObjectByType<Light>();
            if (existingDir == null)
            {
                GameObject dirLightObj = new GameObject("Directional_Light_Galpon_Industrial");
                dirLightObj.transform.SetParent(root, false);
                existingDir = dirLightObj.AddComponent<Light>();
                existingDir.type = LightType.Directional;
            }
            existingDir.transform.rotation = Quaternion.Euler(50f, -32f, 0f);
            existingDir.intensity = 1.35f;
            existingDir.color = new Color(0.92f, 0.96f, 1.0f);

            CreateFactoryOverheadLight(root, "Luminaria_Galpon_Oeste", new Vector3(-2.1f, 3.2f, 0.15f), new Color(0.88f, 0.95f, 1.0f), 2.2f);
            CreateFactoryOverheadLight(root, "Luminaria_Galpon_Este", new Vector3(1.4f, 3.2f, 0.15f), new Color(0.88f, 0.95f, 1.0f), 2.2f);

            GameObject probeObj = new GameObject("ReflectionProbe_Metalurgica_Vidoret");
            probeObj.transform.SetParent(root, false);
            probeObj.transform.position = new Vector3(-0.55f, 1.25f, 0.15f);
            ReflectionProbe probe = probeObj.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.size = new Vector3(16f, 8f, 14f);
            probe.intensity = 1.15f;

            return camCtrl;
        }

        private static void CreateFactoryOverheadLight(Transform parent, string name, Vector3 pos, Color col, float intensity)
        {
            GameObject lObj = new GameObject(name);
            lObj.transform.SetParent(parent, false);
            lObj.transform.position = pos;
            Light l = lObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 11f;
            l.intensity = intensity;
            l.color = col;
        }

        // Construye el Canvas principal con la barra superior, pestañas y modales
        private static void BuildRedesignedHMICanvas(
            Transform root,
            CNCDatabaseManager dbManager,
            CNCShapeGenerator shapeGen,
            LaserPhysicsEngine physicsEngine,
            SheetMetalTexturePainter sheetPainter,
            CNCKinematicsController kinematics,
            CNCIndustrialCameraController camController,
            CNCAudioManager audioManager)
        {
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                esObj.transform.SetParent(root, false);
                esObj.AddComponent<EventSystem>();
                esObj.AddComponent<StandaloneInputModule>();
            }

            GameObject canvasObj = new GameObject("04_Canvas_HMI_Disenos_Vidoret");
            canvasObj.transform.SetParent(root, false);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            UnityEngine.UI.CanvasScaler scaler = canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            CNCHMIController hmi = canvasObj.AddComponent<CNCHMIController>();
            TutorialManager tutorial = canvasObj.AddComponent<TutorialManager>();

            hmi.DatabaseManager = dbManager;
            hmi.ShapeGenerator = shapeGen;
            hmi.PhysicsEngine = physicsEngine;
            hmi.SheetPainter = sheetPainter;
            hmi.KinematicsController = kinematics;
            hmi.CameraController = camController;
            hmi.AudioManager = audioManager;
            hmi.TutorialController = tutorial;
            tutorial.HMIController = hmi;

            Font uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI Semibold", "Segoe UI", "Arial" }, 18);
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Font monoFont = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Cascadia Mono", "Courier New" }, 18);
            if (monoFont == null) monoFont = uiFont;

            Sprite officialLogoSprite = VioreBrandAssetsGenerator.GetOrCreateVidoretLogoSprite();

            RectTransform topBar = CreateBeveledPanel(canvasObj.transform, "Header_HMI_Top_DisenosVidoret",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 72f),
                VioreBrandAssetsGenerator.DarkHeaderBg, VioreBrandAssetsGenerator.BevelBorderSteel, addSoftShadow: true);

            CreatePanel(topBar, "Header_Green_Accent_Line",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 3f), VioreBrandAssetsGenerator.VioreCorporateGreen);

            hmi.BtnOpenMainMenu = CreateButton(topBar, "Btn_OpenMainMenu", "☰  MENÚ", uiFont, 18,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(0f, 0.5f), new Vector2(82f, 0f), new Vector2(136f, 50f), true);

            hmi.LogoVidoretHeaderImage = CreateOfficialLogoUIImage(
                topBar, "Logo_Disenos_Vidoret_Header", officialLogoSprite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(162f, 0f), new Vector2(54f, 54f));

            CreateLabel(topBar, "Title_Label_Vidoret",
                "<b><color=#FFFFFF>D I S E Ñ O S   V I D O R E T</color></b>\n<size=13><color=#22C55E><b>F I B E R   L A S E R   C N C   S Y S T E M   v 2 . 6</b></color></size>",
                uiFont, 21, TextAnchor.MiddleLeft, Color.white,
                new Vector2(0f, 0f), new Vector2(0.45f, 1f), new Vector2(226f, 0f), new Vector2(0f, 0f));

            RectTransform statusBadge = CreateBeveledPanel(topBar, "Badge_Machine_Status_Online",
                new Vector2(0.45f, 0.5f), new Vector2(0.45f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(30f, 0f), new Vector2(265f, 46f),
                new Color32(0x10, 0x24, 0x18, 0xFF), VioreBrandAssetsGenerator.VioreCorporateGreen);

            hmi.TxtMachineConnectionStatus = CreateLabel(statusBadge, "Txt_OnlineStatus",
                "<b><color=#22C55E>● ONLINE - READY</color></b>",
                monoFont, 18, TextAnchor.MiddleCenter, VioreBrandAssetsGenerator.VioreCorporateGreen,
                Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f));

            hmi.BtnTopOpenFullSqlModal = CreateButton(topBar, "Btn_TopOpenFullSql", "📊 TABLA SQL", uiFont, 17,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(1f, 0.5f), new Vector2(-832f, 0f), new Vector2(142f, 48f), true);

            hmi.BtnCamIso = CreateButton(topBar, "Btn_CamIso", "Vista 3D", uiFont, 17,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(1f, 0.5f), new Vector2(-695f, 0f), new Vector2(118f, 48f), true);
            hmi.BtnCamTop2D = CreateButton(topBar, "Btn_CamTop", "Planta 2D", uiFont, 17,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(1f, 0.5f), new Vector2(-568f, 0f), new Vector2(122f, 48f), true);
            hmi.BtnCamSideSparks = CreateButton(topBar, "Btn_CamSide", "Chispas", uiFont, 17,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(1f, 0.5f), new Vector2(-438f, 0f), new Vector2(122f, 48f), true);
            hmi.BtnCamFollowNozzle = CreateButton(topBar, "Btn_CamNozzle", "Cabezal", uiFont, 17,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(1f, 0.5f), new Vector2(-308f, 0f), new Vector2(122f, 48f), true);

            hmi.BtnToggleFreeView = CreateButton(topBar, "Btn_ToggleFreeView", "👁 VISTA LIBRE", uiFont, 17,
                new Color32(0x16, 0x5B, 0x33, 0xFF), new Vector2(1f, 0.5f), new Vector2(-125f, 0f), new Vector2(218f, 50f), true);
            hmi.TxtToggleFreeViewLabel = hmi.BtnToggleFreeView.GetComponentInChildren<UnityEngine.UI.Text>();

            RectTransform rightPanel = CreateBeveledPanel(canvasObj.transform, "Panel_Lateral_Derecho_3Pestanas",
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-12f, 32f), new Vector2(650f, -236f),
                VioreBrandAssetsGenerator.GraphitePanelBg, VioreBrandAssetsGenerator.BevelBorderSteel, addSoftShadow: true);
            hmi.RightTabbedPanelRoot = rightPanel.gameObject;

            hmi.BtnTab1PiezaChapa = CreateButtonTopLeft(rightPanel, "Btn_Tab1_FormasCorte",
                "FORMAS DE CORTE", uiFont, 17,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(14f, -12f), new Vector2(202f, 56f), true);

            hmi.BtnTab2ParametrosLaser = CreateButtonTopLeft(rightPanel, "Btn_Tab2_ParametrosLaser",
                "PARÁMETROS LÁSER", uiFont, 17,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(224f, -12f), new Vector2(202f, 56f), true);

            hmi.BtnTab3RegistroDB = CreateButtonTopLeft(rightPanel, "Btn_Tab3_BaseDatosSQL",
                "BASE DE DATOS SQL", uiFont, 17,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(434f, -12f), new Vector2(202f, 56f), true);

            CreatePanel(rightPanel, "Tab_Divider_Line",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -74f), new Vector2(-28f, 2f), VioreBrandAssetsGenerator.VioreCorporateGreen);

            RectTransform tab1Root = CreateTabContentContainer(rightPanel, "Tab1_FormasDeCorte_Content");
            RectTransform tab2Root = CreateTabContentContainer(rightPanel, "Tab2_ParametrosLaser_Content");
            RectTransform tab3Root = CreateTabContentContainer(rightPanel, "Tab3_BaseDatosSQL_Content");

            hmi.Tab1ContentRoot = tab1Root.gameObject;
            hmi.Tab2ContentRoot = tab2Root.gameObject;
            hmi.Tab3ContentRoot = tab3Root.gameObject;

            BuildTab1FormasDeCorte(tab1Root, hmi, uiFont, monoFont);
            BuildTab2ParametrosLaser(tab2Root, hmi, uiFont, monoFont);
            BuildTab3BaseDeDatosSQL(tab3Root, hmi, uiFont, monoFont);

            BuildLargeBottomTelemetryBar(canvasObj.transform, hmi, uiFont, monoFont);
            BuildTutorialOverlay(canvasObj.transform, tutorial, uiFont, officialLogoSprite);
            BuildFullScreenInAppSqlModal(canvasObj.transform, hmi, uiFont, monoFont, officialLogoSprite);
            BuildMainMenuOverlay(canvasObj.transform, hmi, uiFont, officialLogoSprite);
            BuildOptionsAudioModal(canvasObj.transform, hmi, uiFont, monoFont, officialLogoSprite);
        }

        private static UnityEngine.UI.Image CreateOfficialLogoUIImage(
            Transform parent,
            string name,
            Sprite logoSprite,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = logoSprite;
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        private static RectTransform CreateTabContentContainer(RectTransform rightPanel, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(rightPanel, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(18f, 14f);
            rt.offsetMax = new Vector2(-18f, -82f);
            return rt;
        }

        // Construye la pestaña 1 con el catálogo de formas y selectores de chapa
        private static void BuildTab1FormasDeCorte(RectTransform tabRoot, CNCHMIController hmi, Font uiFont, Font monoFont)
        {
            float y = -4f;

            CreateLargeSectionTitle(tabRoot, "CATÁLOGO DE FORMAS CAD/CAM (5 PIEZAS)", uiFont, ref y);

            string[] titles =
            {
                "1. PLACA RECTANGULAR ESTÁNDAR",
                "2. BRIDA CON PERFORACIÓN CENTRAL (ARANDELA CUADRADA)",
                "3. CHAPA PERFORADA MULTIPUNTO (4 AGUJEROS)",
                "4. DISCO / ENGRANAJE CIRCULAR INDUSTRIAL",
                "5. PIEZA CORPORATIVA \"DV\" (LOGO DISEÑOS VIDORET)"
            };

            string[] descriptions =
            {
                "Rectángulo simple parametrizable por Ancho y Alto (mm).",
                "Secuencia CAM: 1° Círculo central interno → 2° Borde exterior.",
                "Placa de anclaje: 1° 4 agujeros simétricos → 2° Borde exterior.",
                "Disco circular perfecto parametrizable por Diámetro (mm).",
                "Trazo vectorial del monograma oficial DV cortado sobre chapa."
            };

            hmi.ShapeCatalogButtons = new UnityEngine.UI.Button[5];
            hmi.ShapeCatalogButtonBgs = new UnityEngine.UI.Image[5];

            for (int i = 0; i < 5; i++)
            {
                CNCGeometryType gType = (CNCGeometryType)i;
                Sprite iconSpr = VioreBrandAssetsGenerator.GetOrCreateShapePreviewSprite(gType);

                GameObject btnGo = new GameObject($"Btn_ShapeCatalog_{i + 1}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
                btnGo.transform.SetParent(tabRoot, false);
                RectTransform rt = btnGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, y);
                rt.sizeDelta = new Vector2(-6f, 64f);

                UnityEngine.UI.Image bg = btnGo.GetComponent<UnityEngine.UI.Image>();
                bg.color = new Color32(0x1B, 0x22, 0x2D, 0xFF);

                var outline = btnGo.AddComponent<UnityEngine.UI.Outline>();
                outline.effectColor = VioreBrandAssetsGenerator.BevelBorderSteel;
                outline.effectDistance = new Vector2(1.5f, -1.5f);

                CreateOfficialLogoUIImage(btnGo.transform, "Icon_Shape", iconSpr,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(50f, 50f));

                CreateLabel(btnGo.transform, "Txt_ShapeTitle",
                    $"<b><color=#FFFFFF>{titles[i]}</color></b>\n<size=14><color=#9CA3AF>{descriptions[i]}</color></size>",
                    uiFont, 16, TextAnchor.MiddleLeft, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(72f, 4f), new Vector2(-12f, -4f));

                UnityEngine.UI.Button btn = btnGo.GetComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = bg;

                hmi.ShapeCatalogButtons[i] = btn;
                hmi.ShapeCatalogButtonBgs[i] = bg;

                y -= 70f;
            }

            y -= 4f;
            CreateLargeSectionTitle(tabRoot, "DIMENSIONES (mm) Y CHAPA SQLITE", uiFont, ref y);

            CreateInlineLabel(tabRoot, "Ancho/Ø:", uiFont, 17, 4f, y, 90f, 42f);
            hmi.InputAnchoRectMm = CreateLargeInputField(tabRoot, "Input_Ancho", "260", monoFont, 18, new Vector2(92f, y), new Vector2(86f, 42f));

            CreateInlineLabel(tabRoot, "Alto Y:", uiFont, 17, 192f, y, 75f, 42f);
            hmi.InputLargoRectMm = CreateLargeInputField(tabRoot, "Input_Largo", "180", monoFont, 18, new Vector2(262f, y), new Vector2(86f, 42f));

            CreateInlineLabel(tabRoot, "Radio Int:", uiFont, 17, 360f, y, 95f, 42f);
            hmi.InputRadioInternoMm = CreateLargeInputField(tabRoot, "Input_Radio", "24", monoFont, 18, new Vector2(452f, y), new Vector2(76f, 42f));

            hmi.BtnPreviewCAD = CreateButtonTopLeft(tabRoot, "Btn_PreviewCAD", "⟳", uiFont, 20,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(538f, y), new Vector2(70f, 42f), true);
            y -= 52f;

            CreateInlineLabel(tabRoot, "Material:", uiFont, 18, 4f, y, 100f, 44f);
            hmi.MaterialDropdown = CreateLargeDropdown(tabRoot, "Dropdown_Material", uiFont, 17, new Vector2(102f, y), new Vector2(506f, 44f));
            y -= 52f;

            CreateInlineLabel(tabRoot, "Espesor:", uiFont, 18, 4f, y, 100f, 44f);
            hmi.ThicknessDropdown = CreateLargeDropdown(tabRoot, "Dropdown_Espesor", uiFont, 17, new Vector2(102f, y), new Vector2(320f, 44f));

            hmi.BtnLoadFactoryParams = CreateButtonTopLeft(tabRoot, "Btn_LoadFactory",
                "✔ PARÁM. FÁBRICA", uiFont, 16,
                new Color32(0x15, 0x5E, 0x34, 0xFF), new Vector2(430f, y), new Vector2(178f, 44f), true);
        }

        // Construye la pestaña 2 con los sliders de potencia, velocidad, presión y gas
        private static void BuildTab2ParametrosLaser(RectTransform tabRoot, CNCHMIController hmi, Font uiFont, Font monoFont)
        {
            float y = -6f;

            CreateLargeSectionTitle(tabRoot, "PARÁMETROS DE CORTE EN TIEMPO REAL", uiFont, ref y);

            hmi.SliderPotenciaW = CreateLargeSliderWithPlusMinus(
                tabRoot, "Potencia del Láser (500 – 6000 W):", uiFont, monoFont,
                500f, 6000f, 2200f, ref y,
                out hmi.TxtPotenciaValue, out hmi.BtnPotenciaMinus, out hmi.BtnPotenciaPlus);

            hmi.SliderVelocidadMms = CreateLargeSliderWithPlusMinus(
                tabRoot, "Velocidad de Avance (5 – 150 mm/s):", uiFont, monoFont,
                5f, 150f, 42f, ref y,
                out hmi.TxtVelocidadValue, out hmi.BtnVelocidadMinus, out hmi.BtnVelocidadPlus);

            hmi.SliderPresionBar = CreateLargeSliderWithPlusMinus(
                tabRoot, "Presión de Gas (1 – 20 Bar):", uiFont, monoFont,
                1f, 20f, 1.8f, ref y,
                out hmi.TxtPresionValue, out hmi.BtnPresionMinus, out hmi.BtnPresionPlus);

            CreateInlineLabel(tabRoot, "Gas Activo:", uiFont, 19, 4f, y, 140f, 48f);
            hmi.GasTypeDropdown = CreateLargeDropdown(tabRoot, "Dropdown_Gas", uiFont, 18, new Vector2(140f, y), new Vector2(245f, 48f));

            CreateInlineLabel(tabRoot, "Sim:", uiFont, 19, 398f, y, 60f, 48f);
            hmi.TxtSimSpeedValue = CreateInlineLabel(tabRoot, "1.5x", monoFont, 19, 545f, y, 60f, 48f);
            hmi.TxtSimSpeedValue.color = VioreBrandAssetsGenerator.VioreNeonGreen;
            hmi.SliderSimSpeed = CreateSimpleLargeSlider(tabRoot, "Slider_SimSpeed", 0.5f, 5.0f, 1.5f, new Vector2(445f, y - 10f), new Vector2(96f, 28f));
            y -= 66f;

            CreateLargeSectionTitle(tabRoot, "DEMOSTRACIÓN DE ESTADOS EN VIVO", uiFont, ref y);

            hmi.BtnPresetSinPerforacion = CreateButtonTopLeft(tabRoot, "Btn_ForceNoPierce",
                "SIN PERFORACIÓN", uiFont, 18,
                new Color32(0x85, 0x4D, 0x0E, 0xFF), new Vector2(4f, y), new Vector2(194f, 58f), true);

            hmi.BtnPresetOptimo = CreateButtonTopLeft(tabRoot, "Btn_ForceOptimo",
                "CORTE ÓPTIMO", uiFont, 18,
                new Color32(0x15, 0x68, 0x36, 0xFF), new Vector2(208f, y), new Vector2(194f, 58f), true);

            hmi.BtnPresetSobrequemado = CreateButtonTopLeft(tabRoot, "Btn_ForceOverburn",
                "SOBREQUEMADO", uiFont, 18,
                new Color32(0x99, 0x1B, 0x1B, 0xFF), new Vector2(412f, y), new Vector2(194f, 58f), true);
        }

        // Construye la pestaña 3 con el visor integrado de base de datos SQL
        private static void BuildTab3BaseDeDatosSQL(RectTransform tabRoot, CNCHMIController hmi, Font uiFont, Font monoFont)
        {
            float y = -4f;

            CreateLargeSectionTitle(tabRoot, "VISOR INTEGRADO DE BASE DE DATOS SQL", uiFont, ref y);

            hmi.BtnFilterAll = CreateButtonTopLeft(tabRoot, "Btn_Filter_All",
                "TODOS", uiFont, 16,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(4f, y), new Vector2(115f, 42f), true);

            hmi.BtnFilterOptimal = CreateButtonTopLeft(tabRoot, "Btn_Filter_Optimal",
                "● ÓPTIMOS", uiFont, 16,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(126f, y), new Vector2(130f, 42f), true);

            hmi.BtnFilterFailed = CreateButtonTopLeft(tabRoot, "Btn_Filter_Failed",
                "▲ FALLIDOS", uiFont, 16,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(263f, y), new Vector2(130f, 42f), true);

            hmi.TxtSqlCountSummary = CreateInlineLabel(tabRoot,
                "<b>Mostrando registros SQL</b>", uiFont, 15, 402f, y - 4f, 206f, 36f);
            hmi.TxtSqlCountSummary.alignment = TextAnchor.MiddleRight;
            hmi.TxtSqlCountSummary.color = VioreBrandAssetsGenerator.GalvanizedSteelLight;
            y -= 50f;

            RectTransform tableHeader = CreateBeveledPanel(tabRoot, "SQL_Table_Fixed_Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y), new Vector2(-6f, 38f),
                VioreBrandAssetsGenerator.DarkHeaderBg, VioreBrandAssetsGenerator.BevelBorderSteel);

            CreateLabel(tableHeader, "Hdr_Cols",
                "<b><color=#22C55E> #ID / HORA</color>     |  PIEZA / MATERIAL Y ESPESOR         |  POT / VEL   |  E (J/mm²) |   ESTADO</b>",
                monoFont, 13, TextAnchor.MiddleLeft, Color.white,
                Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f));
            y -= 42f;

            GameObject scrollGo = new GameObject("SQL_Table_ScrollView", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.ScrollRect));
            scrollGo.transform.SetParent(tabRoot, false);
            RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0f, 1f);
            scrollRt.anchorMax = new Vector2(1f, 1f);
            scrollRt.pivot = new Vector2(0.5f, 1f);
            scrollRt.anchoredPosition = new Vector2(0f, y);
            scrollRt.sizeDelta = new Vector2(-6f, 435f);
            scrollGo.GetComponent<UnityEngine.UI.Image>().color = new Color32(0x0D, 0x0F, 0x13, 0xFF);

            var scrollOutline = scrollGo.AddComponent<UnityEngine.UI.Outline>();
            scrollOutline.effectColor = VioreBrandAssetsGenerator.BevelBorderSteel;
            scrollOutline.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(UnityEngine.UI.Mask), typeof(UnityEngine.UI.Image));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            RectTransform vpRt = viewportGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(4f, 4f);
            vpRt.offsetMax = new Vector2(-4f, -4f);
            viewportGo.GetComponent<UnityEngine.UI.Image>().color = new Color(1f, 1f, 1f, 0.01f);
            viewportGo.GetComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;

            GameObject contentGo = new GameObject("SqlTableRowsContainer", typeof(RectTransform));
            contentGo.transform.SetParent(viewportGo.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 420f);
            hmi.SqlTableRowsContainer = contentRt;

            UnityEngine.UI.ScrollRect sr = scrollGo.GetComponent<UnityEngine.UI.ScrollRect>();
            sr.viewport = vpRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;
            sr.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;

            y -= 448f;

            hmi.BtnOpenSqlWebReport = CreateButtonTopLeft(tabRoot, "Btn_OpenSqlWebReport",
                "📊 ABRIR TABLA SQL COMPLETA (EN SIMULADOR)", uiFont, 15,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(4f, y), new Vector2(342f, 52f), true);

            hmi.BtnExportCSV = CreateButtonTopLeft(tabRoot, "Btn_ExportCSV",
                "💾 Respaldo CSV", uiFont, 15,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(352f, y), new Vector2(138f, 52f), true);

            hmi.BtnClearHistory = CreateButtonTopLeft(tabRoot, "Btn_ClearHistory",
                "🗑 Limpiar", uiFont, 15,
                new Color32(0x37, 0x41, 0x51, 0xFF), new Vector2(496f, y), new Vector2(110f, 52f), true);

            RectTransform toastPanel = CreateBeveledPanel(tabRoot, "Toast_Exportado_Correctamente",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 64f), new Vector2(-12f, 48f),
                new Color32(0x14, 0x53, 0x2D, 0xFA), VioreBrandAssetsGenerator.VioreCorporateGreen);

            hmi.TxtExportToastBanner = CreateLabel(toastPanel, "Txt_ToastMsg",
                "<b>✔ Exportado correctamente</b>", uiFont, 18, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f));

            hmi.ExportToastBannerRoot = toastPanel.gameObject;
            toastPanel.gameObject.SetActive(false);
        }

        // Construye la barra inferior de telemetría con las 4 tarjetas principales
        private static void BuildLargeBottomTelemetryBar(Transform canvasTransform, CNCHMIController hmi, Font uiFont, Font monoFont)
        {
            RectTransform bottomBar = CreateBeveledPanel(canvasTransform, "Barra_Inferior_Telemetria_4Tarjetas",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 10f), new Vector2(-24f, 134f),
                VioreBrandAssetsGenerator.GraphitePanelBg, VioreBrandAssetsGenerator.BevelBorderSteel, addSoftShadow: true);
            hmi.BottomTelemetryBarRoot = bottomBar.gameObject;

            RectTransform card1 = CreateBeveledPanel(bottomBar, "Card1_EstadoCorte",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(16f, 0f), new Vector2(445f, 108f),
                new Color32(0x16, 0x65, 0x34, 0xFF), VioreBrandAssetsGenerator.VioreCorporateGreen);
            hmi.Card1StatusIndicatorBg = card1.GetComponent<UnityEngine.UI.Image>();

            CreateLabel(card1, "Lbl_Card1Header", "<b>E S T A D O   D E L   C O R T E</b>", uiFont, 16, TextAnchor.UpperLeft,
                new Color32(0xD1, 0xFA, 0xE5, 0xFF), Vector2.zero, Vector2.one, new Vector2(16f, 8f), new Vector2(-16f, -8f));

            hmi.TxtCard1StatusMain = CreateLabel(card1, "Txt_Card1Main", "<b>● CORTE ÓPTIMO</b>", uiFont, 24, TextAnchor.MiddleLeft,
                Color.white, Vector2.zero, Vector2.one, new Vector2(16f, 4f), new Vector2(-16f, -12f));

            hmi.TxtCard1StatusSub = CreateLabel(card1, "Txt_Card1Sub", "Penetración limpia | Chispas abajo", uiFont, 17, TextAnchor.LowerLeft,
                new Color32(0xE5, 0xE7, 0xEB, 0xFF), Vector2.zero, Vector2.one, new Vector2(16f, 8f), new Vector2(-16f, -8f));

            RectTransform card2 = CreateBeveledPanel(bottomBar, "Card2_EnergiaAplicada",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(477f, 0f), new Vector2(435f, 108f),
                new Color32(0x1A, 0x20, 0x2C, 0xFF), VioreBrandAssetsGenerator.BevelBorderSteel);

            CreateLabel(card2, "Lbl_Card2Header", "<b>E N E R G Í A   A P L I C A D A   (J/mm²)</b>", uiFont, 16, TextAnchor.UpperLeft,
                VioreBrandAssetsGenerator.GalvanizedSteelLight, Vector2.zero, Vector2.one, new Vector2(16f, 8f), new Vector2(-16f, -8f));

            hmi.TxtCard2EnergyMain = CreateLabel(card2, "Txt_Card2Main", "<b>8.10 J/mm²</b>", monoFont, 26, TextAnchor.MiddleLeft,
                VioreBrandAssetsGenerator.VioreNeonGreen, Vector2.zero, Vector2.one, new Vector2(16f, 4f), new Vector2(-16f, -12f));

            hmi.TxtCard2EnergySub = CreateLabel(card2, "Txt_Card2Sub", "Rango Óptimo BD: [6.3 – 10.0 J/mm²]", monoFont, 17, TextAnchor.LowerLeft,
                new Color32(0xE5, 0xE7, 0xEB, 0xFF), Vector2.zero, Vector2.one, new Vector2(16f, 8f), new Vector2(-16f, -8f));

            RectTransform card3 = CreateBeveledPanel(bottomBar, "Card3_AnchoCorteKerf",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(928f, 0f), new Vector2(425f, 108f),
                new Color32(0x1A, 0x20, 0x2C, 0xFF), VioreBrandAssetsGenerator.BevelBorderSteel);

            CreateLabel(card3, "Lbl_Card3Header", "<b>A N C H O   D E   C O R T E   (mm)</b>", uiFont, 16, TextAnchor.UpperLeft,
                VioreBrandAssetsGenerator.GalvanizedSteelLight, Vector2.zero, Vector2.one, new Vector2(16f, 8f), new Vector2(-16f, -8f));

            hmi.TxtCard3KerfMain = CreateLabel(card3, "Txt_Card3Main", "<b>0.198 mm</b>", monoFont, 26, TextAnchor.MiddleLeft,
                Color.white, Vector2.zero, Vector2.one, new Vector2(16f, 4f), new Vector2(-16f, -12f));

            hmi.TxtCard3CoordsSub = CreateLabel(card3, "Txt_Card3Sub", "X:-195.0 Y:-125.0mm (G00 OFF)", monoFont, 17, TextAnchor.LowerLeft,
                VioreBrandAssetsGenerator.VioreCorporateGreen, Vector2.zero, Vector2.one, new Vector2(16f, 8f), new Vector2(-16f, -8f));

            RectTransform card4 = CreateBeveledPanel(bottomBar, "Card4_AccionPrincipalCorte",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-16f, 0f), new Vector2(510f, 108f),
                new Color32(0x1A, 0x20, 0x2C, 0xFF), VioreBrandAssetsGenerator.BevelBorderSteel);

            hmi.BtnGiantStartPauseCut = CreateButtonTopLeft(card4, "Btn_GiantStartPause",
                "▶ INICIAR CORTE", uiFont, 22,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(14f, -12f), new Vector2(342f, 64f), true);
            hmi.BtnGiantStartPauseBg = hmi.BtnGiantStartPauseCut.GetComponent<UnityEngine.UI.Image>();
            hmi.TxtGiantStartPauseLabel = hmi.BtnGiantStartPauseCut.GetComponentInChildren<UnityEngine.UI.Text>();

            hmi.BtnBottomResetCut = CreateButtonTopLeft(card4, "Btn_BottomReset",
                "⏹ RESET", uiFont, 19,
                new Color32(0x37, 0x41, 0x51, 0xFF), new Vector2(368f, -12f), new Vector2(128f, 64f), true);

            hmi.ProgressBarCut = CreateProgressBar(card4, "ProgressBar_CNC_Bottom",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 10f), new Vector2(-14f, 24f));
        }

        // Construye la ventana flotante del tutorial interactivo paso a paso
        private static void BuildTutorialOverlay(Transform canvasTransform, TutorialManager tutorial, Font uiFont, Sprite officialLogoSprite)
        {
            RectTransform tutCard = CreateBeveledPanel(canvasTransform, "Overlay_Tutorial_PasoAPaso",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(24f, 158f), new Vector2(760f, 380f),
                new Color32(0x14, 0x16, 0x19, 0xFA), VioreBrandAssetsGenerator.VioreCorporateGreen, addSoftShadow: true);

            tutorial.TutorialOverlayRoot = tutCard.gameObject;

            RectTransform tutHeader = CreatePanel(tutCard, "Tutorial_Header_Banner",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 48f), new Color32(0x16, 0x5B, 0x33, 0xFF));

            tutorial.LogoVidoretTutorialImage = CreateOfficialLogoUIImage(
                tutHeader, "Logo_Disenos_Vidoret_Tutorial", officialLogoSprite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(38f, 38f));

            tutorial.TxtStepBadge = CreateLabel(tutHeader, "Txt_StepBadge",
                "PASO 1 DE 5 — TUTORIAL GUIADO DISEÑOS VIDORET", uiFont, 18, TextAnchor.MiddleLeft,
                Color.white, Vector2.zero, Vector2.one, new Vector2(60f, 0f), new Vector2(-180f, 0f));
            tutorial.TxtStepBadge.fontStyle = FontStyle.Bold;

            tutorial.BtnSkipTutorial = CreateButton(tutHeader, "Btn_SkipTutorial", "✖ Cerrar Tutorial", uiFont, 16,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(1f, 0.5f), new Vector2(-88f, 0f), new Vector2(156f, 36f), true);

            tutorial.TxtStepTitle = CreateLabel(tutCard, "Txt_StepTitle",
                "1. Bienvenida y Control de Cámara Industrial", uiFont, 24, TextAnchor.MiddleLeft,
                VioreBrandAssetsGenerator.VioreNeonGreen,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -100f), new Vector2(-22f, -54f));
            tutorial.TxtStepTitle.fontStyle = FontStyle.Bold;

            tutorial.TxtStepDescription = CreateLabel(tutCard, "Txt_StepDescription",
                "Descripción detallada del paso...", uiFont, 19, TextAnchor.UpperLeft,
                new Color32(0xF3, 0xF4, 0xF6, 0xFF),
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(22f, 82f), new Vector2(-22f, -108f));

            tutorial.BtnPrevStep = CreateButton(tutCard, "Btn_PrevStep", "◀  ANTERIOR", uiFont, 19,
                new Color32(0x37, 0x41, 0x51, 0xFF), new Vector2(0f, 0f), new Vector2(122f, 40f), new Vector2(200f, 56f), true);

            tutorial.BtnNextStep = CreateButton(tutCard, "Btn_NextStep", "SIGUIENTE PASO  ▶", uiFont, 20,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(1f, 0f), new Vector2(-152f, 40f), new Vector2(260f, 56f), true);
            tutorial.TxtNextButtonLabel = tutorial.BtnNextStep.GetComponentInChildren<UnityEngine.UI.Text>();

            tutCard.gameObject.SetActive(false);
        }

        // Construye la ventana de base de datos SQL en pantalla completa
        private static void BuildFullScreenInAppSqlModal(
            Transform canvasTransform,
            CNCHMIController hmi,
            Font uiFont,
            Font monoFont,
            Sprite officialLogoSprite)
        {
            RectTransform overlay = CreatePanel(canvasTransform, "FullScreenSqlModal_Overlay",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color32(0x08, 0x0B, 0x0F, 0xF2));
            hmi.FullScreenSqlModalRoot = overlay.gameObject;

            RectTransform window = CreateBeveledPanel(overlay, "FullScreenSql_Window_Card",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1840f, 980f),
                VioreBrandAssetsGenerator.GraphiteBlack, VioreBrandAssetsGenerator.VioreCorporateGreen, addSoftShadow: true);

            RectTransform header = CreateBeveledPanel(window, "FullSql_Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 68f),
                VioreBrandAssetsGenerator.DarkHeaderBg, VioreBrandAssetsGenerator.BevelBorderSteel);

            CreatePanel(header, "Green_Bottom_Border",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 3f), VioreBrandAssetsGenerator.VioreCorporateGreen);

            hmi.LogoVidoretFullSqlImage = CreateOfficialLogoUIImage(
                header, "Logo_Disenos_Vidoret_FullSQL", officialLogoSprite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(48f, 48f));

            CreateLabel(header, "Txt_FullSql_Title",
                "<b><color=#FFFFFF>D I S E Ñ O S   V I D O R E T   —   BASE DE DATOS RELACIONAL SQLITE</color></b>\n" +
                "<size=14><color=#22C55E><b>VISOR INTEGRADO DE TABLAS SQL (Historial_Ensayos_Corte &amp; Catalogo_Materiales_Espesores)</b></color></size>",
                uiFont, 20, TextAnchor.MiddleLeft, Color.white,
                new Vector2(0f, 0f), new Vector2(0.75f, 1f), new Vector2(80f, 0f), Vector2.zero);

            hmi.BtnCloseFullScreenSql = CreateButton(header, "Btn_CloseFullSql",
                "✖   CERRAR TABLA SQL Y VOLVER AL SIMULADOR", uiFont, 17,
                new Color32(0x99, 0x1B, 0x1B, 0xFF), new Vector2(1f, 0.5f), new Vector2(-215f, 0f), new Vector2(395f, 46f), true);

            CreateSqlKpiCard(window, "KPI_1_Total", "TOTAL ENSAYOS SQL", "3", Color.white, VioreBrandAssetsGenerator.VioreCorporateGreen,
                new Vector2(20f, -82f), new Vector2(435f, 84f), uiFont, monoFont, out hmi.TxtFullSqlKpiTotal);

            CreateSqlKpiCard(window, "KPI_2_Optimos", "CORTES ÓPTIMOS (CORTE_OPTIMO)", "1 (33%)", new Color32(0x4A, 0xDE, 0x80, 0xFF), VioreBrandAssetsGenerator.VioreCorporateGreen,
                new Vector2(475f, -82f), new Vector2(435f, 84f), uiFont, monoFont, out hmi.TxtFullSqlKpiOptimos);

            CreateSqlKpiCard(window, "KPI_3_SinPerforar", "FALLO SIN PERFORACIÓN", "1", new Color32(0xFA, 0xCC, 0x15, 0xFF), new Color32(0xEA, 0xB3, 0x08, 0xFF),
                new Vector2(930f, -82f), new Vector2(435f, 84f), uiFont, monoFont, out hmi.TxtFullSqlKpiSinPerforar);

            CreateSqlKpiCard(window, "KPI_4_Sobrequemado", "ALERTA SOBREQUEMADO / ESCORIA", "1", new Color32(0xF8, 0x71, 0x71, 0xFF), new Color32(0xEF, 0x44, 0x44, 0xFF),
                new Vector2(1385f, -82f), new Vector2(435f, 84f), uiFont, monoFont, out hmi.TxtFullSqlKpiSobrequemado);

            float toolbarY = -178f;

            hmi.BtnFullSqlTable1History = CreateButtonTopLeft(window, "Btn_SqlTable1_History",
                "📊 TABLA 1: HISTORIAL_ENSAYOS_CORTE (MIS DATOS DE CORTE)", uiFont, 16,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(20f, toolbarY), new Vector2(485f, 48f), true);

            hmi.BtnFullSqlTable2Catalog = CreateButtonTopLeft(window, "Btn_SqlTable2_Catalog",
                "📘 TABLA 2: CATALOGO_MATERIALES_ESPESORES (27 BWG)", uiFont, 16,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(515f, toolbarY), new Vector2(465f, 48f), true);

            hmi.BtnFullSqlFilterAll = CreateButtonTopLeft(window, "Btn_FullFilter_All",
                "TODOS", uiFont, 15,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(1010f, toolbarY), new Vector2(115f, 48f), true);

            hmi.BtnFullSqlFilterOptimos = CreateButtonTopLeft(window, "Btn_FullFilter_Optimos",
                "● ÓPTIMOS", uiFont, 15,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(1133f, toolbarY), new Vector2(130f, 48f), true);

            hmi.BtnFullSqlFilterFallidos = CreateButtonTopLeft(window, "Btn_FullFilter_Fallidos",
                "▲ FALLIDOS", uiFont, 15,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(1271f, toolbarY), new Vector2(130f, 48f), true);

            hmi.BtnFullSqlExportCsv = CreateButtonTopLeft(window, "Btn_FullExportCsv",
                "💾 Guardar CSV", uiFont, 15,
                new Color32(0x16, 0x5B, 0x33, 0xFF), new Vector2(1425f, toolbarY), new Vector2(195f, 48f), true);

            hmi.BtnFullSqlClearHistory = CreateButtonTopLeft(window, "Btn_FullClearHistory",
                "🗑 Limpiar Historial", uiFont, 15,
                new Color32(0x37, 0x41, 0x51, 0xFF), new Vector2(1628f, toolbarY), new Vector2(192f, 48f), true);

            RectTransform queryBanner = CreateBeveledPanel(window, "SQL_Live_Query_Banner",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -234f), new Vector2(-40f, 36f),
                new Color32(0x09, 0x0D, 0x14, 0xFF), new Color32(0x1E, 0x3A, 0x2F, 0xFF));

            hmi.TxtFullSqlQueryBanner = CreateLabel(queryBanner, "Txt_SqlQuery",
                "<b><color=#22C55E>SQL QUERY &gt;</color></b> SELECT * FROM Historial_Ensayos_Corte ORDER BY ID_Ensayo DESC;",
                monoFont, 13, TextAnchor.MiddleLeft, new Color32(0xA7, 0xF3, 0xD0, 0xFF),
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f));

            RectTransform colHeader = CreateBeveledPanel(window, "FullSql_Column_Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -278f), new Vector2(-40f, 44f),
                VioreBrandAssetsGenerator.DarkHeaderBg, VioreBrandAssetsGenerator.VioreCorporateGreen);

            hmi.TxtFullSqlColumnHeader = CreateLabel(colHeader, "Txt_Cols",
                "<b>#ID | FECHA Y HORA | PIEZA CORTADA | MATERIAL Y ESPESOR | POTENCIA | VELOCIDAD | GAS / PRESIÓN | ENERGÍA | KERF | TIEMPO | ESTADO</b>",
                monoFont, 14, TextAnchor.MiddleLeft, Color.white,
                Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f));

            GameObject scrollGo = new GameObject("FullSql_Table_ScrollView", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.ScrollRect));
            scrollGo.transform.SetParent(window, false);
            RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0f, 1f);
            scrollRt.anchorMax = new Vector2(1f, 1f);
            scrollRt.pivot = new Vector2(0.5f, 1f);
            scrollRt.anchoredPosition = new Vector2(0f, -326f);
            scrollRt.sizeDelta = new Vector2(-40f, 632f);
            scrollGo.GetComponent<UnityEngine.UI.Image>().color = new Color32(0x0D, 0x10, 0x15, 0xFF);

            var scrollOutline = scrollGo.AddComponent<UnityEngine.UI.Outline>();
            scrollOutline.effectColor = VioreBrandAssetsGenerator.BevelBorderSteel;
            scrollOutline.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(UnityEngine.UI.Mask), typeof(UnityEngine.UI.Image));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            RectTransform vpRt = viewportGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(6f, 6f);
            vpRt.offsetMax = new Vector2(-6f, -6f);
            viewportGo.GetComponent<UnityEngine.UI.Image>().color = new Color(1f, 1f, 1f, 0.01f);
            viewportGo.GetComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;

            GameObject contentGo = new GameObject("FullSqlRowsContainer", typeof(RectTransform));
            contentGo.transform.SetParent(viewportGo.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 600f);
            hmi.FullSqlRowsContainer = contentRt;

            UnityEngine.UI.ScrollRect sr = scrollGo.GetComponent<UnityEngine.UI.ScrollRect>();
            sr.viewport = vpRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 32f;
            sr.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;

            overlay.gameObject.SetActive(false);
        }

        private static void CreateSqlKpiCard(
            RectTransform parent,
            string name,
            string label,
            string defaultVal,
            Color valueColor,
            Color leftBarColor,
            Vector2 topLeftPos,
            Vector2 size,
            Font uiFont,
            Font monoFont,
            out UnityEngine.UI.Text valueText)
        {
            RectTransform card = CreateBeveledPanel(parent, name,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                topLeftPos, size, new Color32(0x18, 0x20, 0x2C, 0xFF), VioreBrandAssetsGenerator.BevelBorderSteel);

            CreatePanel(card, "Left_Accent",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(6f, 0f), leftBarColor);

            CreateLabel(card, "Lbl_Kpi", "<b>" + label + "</b>", uiFont, 14, TextAnchor.UpperLeft,
                VioreBrandAssetsGenerator.GalvanizedSteelLight, Vector2.zero, Vector2.one, new Vector2(18f, 8f), new Vector2(-12f, -8f));

            valueText = CreateLabel(card, "Val_Kpi", "<b>" + defaultVal + "</b>", monoFont, 28, TextAnchor.LowerLeft,
                valueColor, Vector2.zero, Vector2.one, new Vector2(18f, 8f), new Vector2(-12f, -8f));
        }

        // Construye el menú principal de inicio del simulador
        private static void BuildMainMenuOverlay(Transform canvasTransform, CNCHMIController hmi, Font uiFont, Sprite officialLogoSprite)
        {
            RectTransform menuOverlay = CreatePanel(canvasTransform, "MainMenuPanel_Overlay",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color32(0x0B, 0x0E, 0x12, 0xCC));
            hmi.MainMenuPanelRoot = menuOverlay.gameObject;

            RectTransform card = CreateBeveledPanel(menuOverlay, "MainMenu_Center_Card",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(700f, 740f),
                VioreBrandAssetsGenerator.GraphiteBlack, VioreBrandAssetsGenerator.VioreCorporateGreen, addSoftShadow: true);

            CreatePanel(card, "Top_Green_Strip",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 6f), VioreBrandAssetsGenerator.VioreCorporateGreen);

            hmi.LogoVidoretMainMenuImage = CreateOfficialLogoUIImage(
                card, "Logo_Disenos_Vidoret_MainMenu", officialLogoSprite,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(118f, 118f));

            CreateLabel(card, "Txt_MainMenuTitle",
                "<b>D I S E Ñ O S   V I D O R E T</b>",
                uiFont, 27, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -190f), new Vector2(-20f, -146f));

            CreateLabel(card, "Txt_MainMenuSubtitle",
                "<color=#22C55E><b>F I B E R   L A S E R   C N C   S Y S T E M   v 2 . 6</b></color>\n<size=15><color=#9CA3AF>CAD/CAM • Termodinámica en Tiempo Real • Base de Datos SQLite</color></size>",
                uiFont, 17, TextAnchor.MiddleCenter, VioreBrandAssetsGenerator.GalvanizedSteelLight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -242f), new Vector2(-20f, -192f));

            hmi.BtnMenuStartSimulator = CreateButton(card, "Btn_1_IniciarSimulador",
                "▶   INICIAR SIMULADOR", uiFont, 21,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(0.5f, 1f), new Vector2(0f, -295f), new Vector2(410f, 62f), true);

            hmi.BtnMenuOpenSqlDatabase = CreateButton(card, "Btn_2_VerTablaSQL",
                "📊   VER TABLA SQL (MIS DATOS)", uiFont, 20,
                new Color32(0x16, 0x5B, 0x33, 0xFF), new Vector2(0.5f, 1f), new Vector2(0f, -372f), new Vector2(410f, 62f), true);

            hmi.BtnMenuGuidedTutorial = CreateButton(card, "Btn_3_TutorialGuiado",
                "📘   TUTORIAL GUIADO", uiFont, 20,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(0.5f, 1f), new Vector2(0f, -449f), new Vector2(410f, 62f), true);

            hmi.BtnMenuOptionsAudio = CreateButton(card, "Btn_4_OpcionesYAudio",
                "⚙   OPCIONES Y AUDIO", uiFont, 20,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(0.5f, 1f), new Vector2(0f, -526f), new Vector2(410f, 62f), true);

            hmi.BtnMenuQuit = CreateButton(card, "Btn_5_Salir",
                "✖   SALIR", uiFont, 20,
                new Color32(0x37, 0x41, 0x51, 0xFF), new Vector2(0.5f, 1f), new Vector2(0f, -603f), new Vector2(410f, 62f), true);

            CreateLabel(card, "Txt_FooterInfo",
                "<color=#9CA3AF>Proyecto Final Universitario — Diseños Vidoret CAD/CAM CNC</color>",
                uiFont, 16, TextAnchor.MiddleCenter, VioreBrandAssetsGenerator.GalvanizedSteelLight,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 16f), new Vector2(-20f, 48f));
        }

        // Construye la ventana modal de opciones de audio y sensibilidad de cámara
        private static void BuildOptionsAudioModal(Transform canvasTransform, CNCHMIController hmi, Font uiFont, Font monoFont, Sprite officialLogoSprite)
        {
            RectTransform modalOverlay = CreatePanel(canvasTransform, "OptionsModalPanel_Overlay",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color32(0x09, 0x0C, 0x10, 0xDF));
            hmi.OptionsModalPanelRoot = modalOverlay.gameObject;

            RectTransform card = CreateBeveledPanel(modalOverlay, "Options_Center_Card",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(720f, 620f),
                VioreBrandAssetsGenerator.GraphiteBlack, VioreBrandAssetsGenerator.VioreCorporateGreen, addSoftShadow: true);

            float y = -22f;
            CreateLargeSectionTitle(card, "OPCIONES Y AUDIO — DISEÑOS VIDORET", uiFont, ref y);

            hmi.LogoVidoretOptionsImage = CreateOfficialLogoUIImage(
                card, "Logo_Disenos_Vidoret_Options", officialLogoSprite,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -22f), new Vector2(44f, 44f));

            y -= 8f;

            hmi.SliderOptMasterVol = CreateOptionModalSlider(card, "Volumen General (Master):", uiFont, monoFont,
                0f, 1f, 0.85f, ref y, out hmi.TxtOptMasterVolValue);

            hmi.SliderOptLaserVol = CreateOptionModalSlider(card, "Volumen Corte Láser y Motores CNC:", uiFont, monoFont,
                0f, 1f, 0.80f, ref y, out hmi.TxtOptLaserVolValue);

            hmi.SliderOptAmbientVol = CreateOptionModalSlider(card, "Volumen Ambiente de Fábrica (Turbinas):", uiFont, monoFont,
                0f, 1f, 0.45f, ref y, out hmi.TxtOptAmbientVolValue);

            hmi.SliderOptCamSensitivity = CreateOptionModalSlider(card, "Sensibilidad de Rotación de Cámara 3D:", uiFont, monoFont,
                0.4f, 2.5f, 1.0f, ref y, out hmi.TxtOptCamSensitivityValue);
            if (hmi.TxtOptCamSensitivityValue != null) hmi.TxtOptCamSensitivityValue.text = "1.0x";

            hmi.ToggleOptMuteAll = CreateLargeToggle(card, "Toggle_MuteAll", "Silenciar Todo el Audio del Simulador (Mute)",
                uiFont, 20, new Vector2(28f, y), new Vector2(640f, 46f));
            y -= 74f;

            hmi.BtnCloseOptionsModal = CreateButton(card, "Btn_CloseOptions",
                "✔   GUARDAR Y VOLVER", uiFont, 21,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(360f, 62f), true);

            modalOverlay.gameObject.SetActive(false);
        }

        // Crea una pieza 3D primitiva con material PBR configurado
        private static GameObject CreatePBRPart(
            string name,
            PrimitiveType type,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Color color,
            float metallic,
            float smoothness,
            Color? emissionColor = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = CreateCompatibleMaterial("Mat_" + name, color, metallic, smoothness, emissionColor);
            }
            return go;
        }

        private static Material CreateCompatibleMaterial(string name, Color color, float metallic, float smoothness, Color? emissionColor = null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            if (sh == null) sh = Shader.Find("Sprites/Default");

            Material mat = new Material(sh) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

            if (emissionColor.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", emissionColor.Value);
            }
            return mat;
        }

        private static Material CreateOfficialTransparentLogoMaterial(string name, Texture2D tex)
        {
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (urpUnlit != null)
            {
                Material mat = new Material(urpUnlit) { name = name };
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.15f);
                mat.EnableKeyword("_ALPHATEST_ON");
                return mat;
            }

            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null)
            {
                return new Material(spriteShader)
                {
                    name = name,
                    mainTexture = tex,
                    color = Color.white
                };
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material fallback = new Material(urpLit) { name = name, mainTexture = tex };
            if (fallback.HasProperty("_BaseMap")) fallback.SetTexture("_BaseMap", tex);
            if (fallback.HasProperty("_BaseColor")) fallback.SetColor("_BaseColor", Color.white);
            if (fallback.HasProperty("_AlphaClip")) fallback.SetFloat("_AlphaClip", 1f);
            if (fallback.HasProperty("_Cutoff")) fallback.SetFloat("_Cutoff", 0.15f);
            fallback.EnableKeyword("_ALPHATEST_ON");
            return fallback;
        }

        private static Material CreateUnlitParticleMaterial(Color color)
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            return new Material(sh) { color = color };
        }

        private static RectTransform CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color bgColor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = bgColor;
            return rt;
        }

        private static RectTransform CreateBeveledPanel(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            Color bgColor,
            Color borderColor,
            bool addSoftShadow = false)
        {
            RectTransform rt = CreatePanel(parent, name, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta, bgColor);
            UnityEngine.UI.Outline outline = rt.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            if (addSoftShadow)
            {
                UnityEngine.UI.Shadow shadow = rt.gameObject.AddComponent<UnityEngine.UI.Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
                shadow.effectDistance = new Vector2(4f, -4f);
            }
            return rt;
        }

        private static void CreateLargeSectionTitle(RectTransform parent, string title, Font font, ref float yCursor)
        {
            RectTransform banner = CreateBeveledPanel(parent, "Header_" + title.Substring(0, Mathf.Min(10, title.Length)),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, yCursor), new Vector2(-6f, 40f),
                VioreBrandAssetsGenerator.DarkHeaderBg, VioreBrandAssetsGenerator.BevelBorderSteel);

            CreatePanel(banner, "Left_Green_Bar",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(6f, 0f), VioreBrandAssetsGenerator.VioreCorporateGreen);

            UnityEngine.UI.Text txt = CreateLabel(banner, "Title", "<b>" + title + "</b>", font, 19, TextAnchor.MiddleLeft,
                VioreBrandAssetsGenerator.VioreCorporateGreen, Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-10f, 0f));
            txt.raycastTarget = false;
            yCursor -= 48f;
        }

        private static UnityEngine.UI.Text CreateLabel(Transform parent, string name, string content, Font font, int fontSize, TextAnchor align, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            UnityEngine.UI.Text txt = go.GetComponent<UnityEngine.UI.Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = color;
            txt.supportRichText = true;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static UnityEngine.UI.Text CreateInlineLabel(RectTransform parent, string text, Font font, int fontSize, float x, float y, float width, float height = 36f)
        {
            GameObject go = new GameObject("Lbl_" + text.Substring(0, Mathf.Min(12, text.Length)), typeof(RectTransform), typeof(UnityEngine.UI.Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width, height);

            UnityEngine.UI.Text t = go.GetComponent<UnityEngine.UI.Text>();
            t.font = font;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = TextAnchor.MiddleLeft;
            t.color = new Color32(0xF3, 0xF4, 0xF6, 0xFF);
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        private static UnityEngine.UI.Button CreateButton(RectTransform parent, string name, string caption, Font font, int fontSize, Color bgColor, Vector2 anchor, Vector2 anchoredPos, Vector2 size, bool addSteelBorder = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = bgColor;

            if (addSteelBorder)
            {
                var outline = go.AddComponent<UnityEngine.UI.Outline>();
                outline.effectColor = VioreBrandAssetsGenerator.BevelBorderSteel;
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }

            UnityEngine.UI.Button btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;

            UnityEngine.UI.Text txt = CreateLabel(go.transform, "Text", "<b>" + caption + "</b>", font, fontSize, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f));
            txt.raycastTarget = false;
            return btn;
        }

        private static UnityEngine.UI.Button CreateButtonTopLeft(RectTransform parent, string name, string caption, Font font, int fontSize, Color bgColor, Vector2 topLeftPos, Vector2 size, bool addSteelBorder = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;

            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = bgColor;

            if (addSteelBorder)
            {
                var outline = go.AddComponent<UnityEngine.UI.Outline>();
                outline.effectColor = VioreBrandAssetsGenerator.BevelBorderSteel;
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }

            UnityEngine.UI.Button btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;

            UnityEngine.UI.Text txt = CreateLabel(go.transform, "Text", "<b>" + caption + "</b>", font, fontSize, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f));
            txt.raycastTarget = false;
            return btn;
        }

        private static UnityEngine.UI.InputField CreateLargeInputField(RectTransform parent, string name, string defaultText, Font font, int fontSize, Vector2 topLeftPos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.InputField));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;

            UnityEngine.UI.Image bg = go.GetComponent<UnityEngine.UI.Image>();
            bg.color = new Color32(0x1F, 0x29, 0x37, 0xFF);

            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = VioreBrandAssetsGenerator.BevelBorderSteel;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            UnityEngine.UI.Text txt = CreateLabel(go.transform, "Text", defaultText, font, fontSize, TextAnchor.MiddleCenter,
                VioreBrandAssetsGenerator.VioreNeonGreen, Vector2.zero, Vector2.one, new Vector2(8f, 2f), new Vector2(-8f, -2f));
            txt.fontStyle = FontStyle.Bold;

            UnityEngine.UI.InputField input = go.GetComponent<UnityEngine.UI.InputField>();
            input.targetGraphic = bg;
            input.textComponent = txt;
            input.text = defaultText;
            return input;
        }

        private static UnityEngine.UI.Slider CreateLargeSliderWithPlusMinus(
            RectTransform parent,
            string title,
            Font labelFont,
            Font monoValueFont,
            float minVal,
            float maxVal,
            float initialVal,
            ref float yCursor,
            out UnityEngine.UI.Text valueLabel,
            out UnityEngine.UI.Button btnMinus,
            out UnityEngine.UI.Button btnPlus)
        {
            CreateInlineLabel(parent, "<b>" + title + "</b>", labelFont, 19, 4f, yCursor, 410f, 34f);
            valueLabel = CreateInlineLabel(parent, $"{initialVal:0.0}", monoValueFont, 21, 420f, yCursor, 182f, 34f);
            valueLabel.alignment = TextAnchor.MiddleRight;
            valueLabel.color = VioreBrandAssetsGenerator.VioreNeonGreen;
            valueLabel.fontStyle = FontStyle.Bold;
            yCursor -= 38f;

            btnMinus = CreateButtonTopLeft(parent, "Btn_Minus_" + title.Substring(0, 6), "−", monoValueFont, 24,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(4f, yCursor), new Vector2(58f, 50f), true);

            UnityEngine.UI.Slider slider = CreateSimpleLargeSlider(parent, "Slider_" + title.Substring(0, 8),
                minVal, maxVal, initialVal, new Vector2(72f, yCursor - 8f), new Vector2(464f, 34f));

            btnPlus = CreateButtonTopLeft(parent, "Btn_Plus_" + title.Substring(0, 6), "+", monoValueFont, 24,
                new Color32(0x1F, 0x29, 0x37, 0xFF), new Vector2(546f, yCursor), new Vector2(58f, 50f), true);

            yCursor -= 76f;
            return slider;
        }

        private static UnityEngine.UI.Slider CreateOptionModalSlider(
            RectTransform parent,
            string title,
            Font labelFont,
            Font monoValueFont,
            float minVal,
            float maxVal,
            float initialVal,
            ref float yCursor,
            out UnityEngine.UI.Text valueLabel)
        {
            CreateInlineLabel(parent, "<b>" + title + "</b>", labelFont, 19, 28f, yCursor, 480f, 34f);
            valueLabel = CreateInlineLabel(parent, $"{Mathf.RoundToInt(initialVal * 100f)}%", monoValueFont, 20, 520f, yCursor, 165f, 34f);
            valueLabel.alignment = TextAnchor.MiddleRight;
            valueLabel.color = VioreBrandAssetsGenerator.VioreNeonGreen;
            valueLabel.fontStyle = FontStyle.Bold;
            yCursor -= 38f;

            UnityEngine.UI.Slider s = CreateSimpleLargeSlider(parent, "OptSlider_" + title.Substring(0, 8),
                minVal, maxVal, initialVal, new Vector2(28f, yCursor), new Vector2(660f, 32f));

            yCursor -= 54f;
            return s;
        }

        private static UnityEngine.UI.Slider CreateSimpleLargeSlider(
            RectTransform parent,
            string name,
            float minVal,
            float maxVal,
            float initialVal,
            Vector2 topLeftPos,
            Vector2 size)
        {
            GameObject sliderGo = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Slider));
            sliderGo.transform.SetParent(parent, false);
            RectTransform rt = sliderGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;

            CreateBeveledPanel(sliderGo.transform, "Background",
                new Vector2(0f, 0.20f), new Vector2(1f, 0.80f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color32(0x1F, 0x29, 0x37, 0xFF), VioreBrandAssetsGenerator.BevelBorderSteel);

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.20f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.80f);
            fillAreaRt.offsetMin = new Vector2(6f, 0f);
            fillAreaRt.offsetMax = new Vector2(-6f, 0f);

            RectTransform fill = CreatePanel(fillArea.transform, "Fill",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, VioreBrandAssetsGenerator.VioreCorporateGreen);

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(10f, 0f);
            handleAreaRt.offsetMax = new Vector2(-10f, 0f);

            RectTransform handle = CreateBeveledPanel(handleArea.transform, "Handle",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(22f, 0f), Color.white, VioreBrandAssetsGenerator.GraphiteBlack);

            UnityEngine.UI.Slider slider = sliderGo.GetComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<UnityEngine.UI.Image>();
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = minVal;
            slider.maxValue = maxVal;
            slider.value = initialVal;
            return slider;
        }

        private static UnityEngine.UI.Toggle CreateLargeToggle(
            RectTransform parent,
            string name,
            string labelText,
            Font font,
            int fontSize,
            Vector2 topLeftPos,
            Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Toggle));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;

            RectTransform boxBg = CreateBeveledPanel(go.transform, "Background",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0f), new Vector2(38f, 38f),
                new Color32(0x1F, 0x29, 0x37, 0xFF), VioreBrandAssetsGenerator.BevelBorderSteel);

            RectTransform check = CreatePanel(boxBg, "Checkmark",
                new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.82f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, VioreBrandAssetsGenerator.VioreCorporateGreen);

            CreateLabel(go.transform, "Label", "<b>" + labelText + "</b>", font, fontSize, TextAnchor.MiddleLeft,
                Color.white, Vector2.zero, Vector2.one, new Vector2(52f, 0f), Vector2.zero);

            UnityEngine.UI.Toggle toggle = go.GetComponent<UnityEngine.UI.Toggle>();
            toggle.targetGraphic = boxBg.GetComponent<UnityEngine.UI.Image>();
            toggle.graphic = check.GetComponent<UnityEngine.UI.Image>();
            toggle.isOn = false;
            return toggle;
        }

        private static UnityEngine.UI.Slider CreateProgressBar(
            RectTransform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Slider));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            CreateBeveledPanel(go.transform, "Background", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color32(0x14, 0x16, 0x19, 0xFF), VioreBrandAssetsGenerator.BevelBorderSteel);

            RectTransform fill = CreatePanel(go.transform, "Fill", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, VioreBrandAssetsGenerator.VioreCorporateGreen);

            UnityEngine.UI.Slider s = go.GetComponent<UnityEngine.UI.Slider>();
            s.interactable = false;
            s.fillRect = fill;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.value = 0f;
            return s;
        }

        private static UnityEngine.UI.Dropdown CreateLargeDropdown(RectTransform parent, string name, Font font, int fontSize, Vector2 topLeftPos, Vector2 size)
        {
            GameObject ddGo = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Dropdown));
            ddGo.transform.SetParent(parent, false);
            RectTransform rt = ddGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;

            UnityEngine.UI.Image ddBg = ddGo.GetComponent<UnityEngine.UI.Image>();
            ddBg.color = new Color32(0x1F, 0x29, 0x37, 0xFF);

            var outline = ddGo.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = VioreBrandAssetsGenerator.BevelBorderSteel;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            UnityEngine.UI.Text mainLabel = CreateLabel(ddGo.transform, "Label", "Seleccionar...", font, fontSize, TextAnchor.MiddleLeft,
                Color.white, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-34f, -2f));

            CreateLabel(ddGo.transform, "Arrow", "▼", font, 16, TextAnchor.MiddleCenter,
                VioreBrandAssetsGenerator.VioreCorporateGreen, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-32f, 0f), Vector2.zero);

            GameObject templateGo = new GameObject("Template", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.ScrollRect));
            templateGo.transform.SetParent(ddGo.transform, false);
            RectTransform templateRt = templateGo.GetComponent<RectTransform>();
            templateRt.anchorMin = new Vector2(0f, 0f);
            templateRt.anchorMax = new Vector2(1f, 0f);
            templateRt.pivot = new Vector2(0.5f, 1f);
            templateRt.anchoredPosition = new Vector2(0f, -2f);
            templateRt.sizeDelta = new Vector2(0f, 280f);
            templateGo.GetComponent<UnityEngine.UI.Image>().color = VioreBrandAssetsGenerator.GraphiteBlack;

            GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(UnityEngine.UI.Mask), typeof(UnityEngine.UI.Image));
            viewportGo.transform.SetParent(templateGo.transform, false);
            RectTransform vpRt = viewportGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.sizeDelta = Vector2.zero;
            viewportGo.GetComponent<UnityEngine.UI.Image>().color = new Color(1f, 1f, 1f, 0.02f);
            viewportGo.GetComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;

            GameObject contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportGo.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 44f);

            GameObject itemGo = new GameObject("Item", typeof(RectTransform), typeof(UnityEngine.UI.Toggle));
            itemGo.transform.SetParent(contentGo.transform, false);
            RectTransform itemRt = itemGo.GetComponent<RectTransform>();
            itemRt.anchorMin = new Vector2(0f, 0.5f);
            itemRt.anchorMax = new Vector2(1f, 0.5f);
            itemRt.sizeDelta = new Vector2(0f, 42f);

            RectTransform itemBg = CreatePanel(itemGo.transform, "Item Background",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color32(0x1F, 0x29, 0x37, 0xFF));

            RectTransform itemCheck = CreatePanel(itemGo.transform, "Item Checkmark",
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color32(0x15, 0x5E, 0x34, 0xCC));

            UnityEngine.UI.Text itemLabel = CreateLabel(itemGo.transform, "Item Label", "Opción", font, fontSize, TextAnchor.MiddleLeft,
                Color.white, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f));

            UnityEngine.UI.Toggle itemToggle = itemGo.GetComponent<UnityEngine.UI.Toggle>();
            itemToggle.targetGraphic = itemBg.GetComponent<UnityEngine.UI.Image>();
            itemToggle.graphic = itemCheck.GetComponent<UnityEngine.UI.Image>();
            itemToggle.isOn = true;

            UnityEngine.UI.ScrollRect sr = templateGo.GetComponent<UnityEngine.UI.ScrollRect>();
            sr.content = contentRt;
            sr.viewport = vpRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;

            UnityEngine.UI.Dropdown dd = ddGo.GetComponent<UnityEngine.UI.Dropdown>();
            dd.targetGraphic = ddBg;
            dd.template = templateRt;
            dd.captionText = mainLabel;
            dd.itemText = itemLabel;

            templateGo.SetActive(false);
            return dd;
        }
    }
}
