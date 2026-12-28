using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class Game : MonoBehaviour {
    enum MenuPage { Main, ModeSelect, StoryRooms, Settings }
    MenuPage menuPage=MenuPage.Main;
    Transform gameWorld, menuWorld;
    readonly List<Transform> menuDoorPivots=new List<Transform>();
    bool doorOpening, cardsOpen, continueStory, uiClickConsumed;
    int hoverCard=-1;
    GUIStyle menuTitleStyle, menuSubStyle, menuButtonStyle, menuSmallStyle, menuDisabledStyle, cardUiStyle;
    Texture2D uiScreenTintTexture, uiPanelTexture, uiButtonTexture, uiHoverTexture, uiAccentTexture, uiDisabledTexture;
    const int StoryRoomCount=4;
    const int Depth = 3; // сложность ИИ
    Pos pos = Pos.Start();
    readonly Transform[] pieces = new Transform[64], tiles = new Transform[64], cards = new Transform[5];
    readonly Dictionary<Color,Material> mats = new();
    int sel=-1, card=-1; bool busy, extra, menu=true, endless; int victories, currentRoom; string msg="Ваш ход";
    readonly List<int> hand = new List<int>{0,1};
    readonly TextMesh[] cardTexts = new TextMesh[5];
    readonly Transform[] cardFaces = new Transform[5], cardAccents = new Transform[5];
    bool freezeNext, shieldNext, furyNext;
    int shieldSquare=-1;
    static readonly string[] CardNames={"ДВОЙНОЙ\nХОД","МОЛОТ","ЗАМОРОЗКА","ТЕЛЕПОРТ","ВОЗРОЖДЕНИЕ","ЩИТ","ЯРОСТЬ","ПЕРЕРОЖДЕНИЕ"};
    static readonly string[] CardSymbols={"Ⅱ","✦","❄","↗","♟","◇","⚡","♛"};
    Camera cam;
    Transform opponentRoot;
    string diagnosticPath;
    bool diagnosticsReady;

    readonly string[] opponentNames={"Смотритель","Механик","Архивариус","Хозяин клуба"};


    static Vector3 At(int i) => new Vector3(i%8,0,i/8);
    static Color TileColor(int i) => (i%8+i/8)%2==0 ? new Color(.075f,.105f,.135f) : new Color(.68f,.59f,.44f);

    static Shader GameShader() {
        // Unity displays unsupported/missing shaders as solid magenta.
        // Select a shader compatible with the active render pipeline instead
        // of blindly choosing the custom URP-only shader.
        bool usesSrp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
        string[] candidates = usesSrp
            ? new[] { "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "ChessRogue/ArcaneLit", "Unlit/Color", "Sprites/Default" }
            : new[] { "ChessRogue/ArcaneLit", "Standard", "Unlit/Color", "Sprites/Default" };
        foreach (string shaderName in candidates) {
            Shader candidate = Shader.Find(shaderName);
            if (candidate != null && candidate.isSupported) return candidate;
        }
        return null;
    }

    void Paint(Transform t, Color c) {
        var r=t.GetComponent<Renderer>();
        if (!mats.TryGetValue(c,out var m)) {
            Shader shader=GameShader();
            if (shader==null) {
                Diag("FATAL: no supported render shader found. Material creation skipped to avoid Unity's magenta error shader.");
                return;
            }
            m=new Material(shader);
            Diag("Material shader selected: "+shader.name+"; supported="+shader.isSupported);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",c);
            if (m.HasProperty("_Color")) m.SetColor("_Color",c);
            if (m.HasProperty("_EmissionColor")) {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor",c*0.34f);
            }
            if (m.HasProperty("_FresnelColor")) m.SetColor("_FresnelColor",Color.Lerp(c,new Color(.22f,.72f,1f),.42f));
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic",.42f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness",.78f);
            m.renderQueue=2000;
            mats[c]=m;
        }
        r.sharedMaterial=m;
    }
    Transform Prim(PrimitiveType type, Vector3 p, Vector3 s, Color c, Transform parent=null) {
        if(parent==null && gameWorld!=null) parent=gameWorld;
        var t=GameObject.CreatePrimitive(type).transform;
        t.SetParent(parent,false); t.localPosition=p; t.localScale=s; Paint(t,c);
        return t;
    }

    void Diag(string message) {
        if (!diagnosticsReady || string.IsNullOrEmpty(diagnosticPath)) return;
        try { File.AppendAllText(diagnosticPath,"["+System.DateTime.Now.ToString("HH:mm:ss.fff")+"] "+message+System.Environment.NewLine); }
        catch { }
    }

    void CaptureUnityLog(string condition,string stackTrace,LogType type) {
        if (type!=LogType.Error && type!=LogType.Exception && type!=LogType.Assert) return;
        Diag("UNITY "+type+": "+condition+"\\n"+stackTrace);
    }

    void OnDestroy() {
        if (diagnosticsReady) Application.logMessageReceived -= CaptureUnityLog;
    }

    void OnApplicationQuit() {
        Diag("Application quit.");
    }

    void Start() {
        diagnosticPath=Path.Combine(Application.persistentDataPath,"CHESS_ROGUE_DIAGNOSTICS.txt");
        try {
            File.WriteAllText(diagnosticPath,"CHESS ROGUE DIAGNOSTICS\\nStarted: "+System.DateTime.Now.ToString("O")+"\\n");
            diagnosticsReady=true;
            Application.logMessageReceived += CaptureUnityLog;
            Diag("Application started. Unity="+Application.unityVersion+"; OS="+SystemInfo.operatingSystem+
                "; GPU="+SystemInfo.graphicsDeviceName+"; API="+SystemInfo.graphicsDeviceType+
                "; resolution="+Screen.width+"x"+Screen.height);
            var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            Diag("Render pipeline: "+(pipeline ? pipeline.GetType().FullName : "Built-in Render Pipeline"));
            Debug.Log("CHESS ROGUE diagnostics file: "+diagnosticPath);
        } catch (System.Exception ex) { Debug.LogError("Diagnostics initialization failed: "+ex); }
        Application.targetFrameRate=60; Screen.orientation=ScreenOrientation.LandscapeLeft;
        AudioListener.volume=PlayerPrefs.GetFloat("CHESS_ROGUE_VOLUME",1f);
        int savedQuality=Mathf.Clamp(PlayerPrefs.GetInt("CHESS_ROGUE_QUALITY",QualitySettings.GetQualityLevel()),0,QualitySettings.names.Length-1);
        QualitySettings.SetQualityLevel(savedQuality,true);
        long perft3=pos.Perft(3);
        Debug.Log("perft(3)="+perft3+" (ожидается 8902)");
        if (perft3!=8902) Debug.LogError("Chess move generator Perft(3) mismatch: "+perft3);
        cam = Camera.main;
        if (!cam) { var cameraObject=new GameObject("Main Camera"); cameraObject.tag="MainCamera"; cam=cameraObject.AddComponent<Camera>(); }
        gameWorld=new GameObject("GameplayWorld").transform;
        Diag("Gameplay world root created.");
        cam.transform.position=new Vector3(3.5f,8,-13);
        cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(.012f,.008f,.035f);
        cam.fieldOfView=44f; cam.nearClipPlane=.1f; cam.farClipPlane=500f; cam.cullingMask=~0;
        foreach (var l in FindObjectsOfType<Light>()) l.enabled=false;
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.24f,.27f,.32f);
        var lamp=new GameObject("Lamp").AddComponent<Light>();
        lamp.transform.SetParent(gameWorld,false);
        lamp.type=LightType.Point; lamp.range=34; lamp.intensity=5.5f; lamp.color=new Color(.72f,.82f,1f);
        lamp.shadows=LightShadows.None; lamp.transform.position=new Vector3(3.5f,6,3.5f);
        var keyLight=new GameObject("GameplayKeyLight").AddComponent<Light>();
        keyLight.transform.SetParent(gameWorld,false);
        keyLight.type=LightType.Directional; keyLight.color=new Color(.82f,.86f,1f);
        keyLight.intensity=1.15f; keyLight.shadows=LightShadows.Soft;
        keyLight.transform.rotation=Quaternion.Euler(48f,-28f,0f);
        var bossFill=new GameObject("BossRimLight").AddComponent<Light>();
        bossFill.transform.SetParent(gameWorld,false);
        bossFill.type=LightType.Point; bossFill.color=new Color(.24f,.68f,1f);
        bossFill.range=18f; bossFill.intensity=3.2f;
        bossFill.transform.position=new Vector3(3.5f,5.5f,10.5f);

        Prim(PrimitiveType.Cube,new Vector3(3.5f,-.4f,3.5f),new Vector3(11,.5f,11),new Color(.035f,.018f,.08f));
        for (int i=0;i<64;i++) tiles[i]=Prim(PrimitiveType.Cube,At(i)+Vector3.down*.1f,new Vector3(1,.2f,1),TileColor(i));
        Scenery();
        var font=Resources.GetBuiltinResource<Font>("Arial.ttf");
        for (int i=0;i<cards.Length;i++) {
            var c=cards[i]=new GameObject("Card").transform; c.SetParent(cam.transform,false);
            c.localPosition=new Vector3(i*1.05f-2.1f,-1.15f,5.1f);
            cardFaces[i]=Prim(PrimitiveType.Cube,Vector3.zero,new Vector3(.92f,1.35f,.045f),new Color(.035f,.025f,.055f),c);
            cardAccents[i]=Prim(PrimitiveType.Cube,new Vector3(0,.61f,-.035f),new Vector3(.78f,.045f,.025f),new Color(.2f,.65f,.75f),c);
            var t=cardTexts[i]=new GameObject("Text").AddComponent<TextMesh>(); t.transform.SetParent(c,false);
            t.transform.localPosition=new Vector3(0,0,-.055f);
            t.transform.localRotation=Quaternion.Euler(0,180,0);
            t.font=font; t.GetComponent<Renderer>().sharedMaterial=font.material;
            t.text=i<hand.Count?CardSymbols[hand[i]]+"\n"+CardNames[hand[i]].Replace("\n"," "):"";
            t.anchor=TextAnchor.MiddleCenter; t.alignment=TextAlignment.Center;
            t.fontSize=29; t.characterSize=.04f;
            t.color=new Color(.96f,.9f,.79f);
            c.gameObject.SetActive(i<hand.Count);
        }
        Redraw();
        gameWorld.gameObject.SetActive(false);
        cardsOpen=false;
        for(int i=0;i<cards.Length;i++) cSetActive(i);
        BuildMenuStyles();
        BuildMenuEnvironment(MenuPage.Main);
        camPos=new Vector3(5.5f,4.2f,-18f);
        camLook=new Vector3(5.5f,2.1f,13.5f);
        look=camLook;
        cam.transform.position=camPos;
        cam.transform.LookAt(camLook);
    }

    readonly Mesh[] meshes=new Mesh[7];
    Vector3 camPos=new(3.5f,11,-5), camLook=new(3.5f,0,3), look=new(3.5f,2,9);
    Animator enemy; Stockfish fish; Texture2D grain; int playing=-1; string engine="";

    void Scenery() {
        fish=new Stockfish();
        var wood=new Texture2D(128,128);
        for (int x=0;x<128;x++) for (int y=0;y<128;y++) wood.SetPixel(x,y,Color.white*(.5f+Mathf.PerlinNoise(x*.15f,y*.01f)*.8f));
        wood.Apply();
        Color woodColor=new Color(.18f,.07f,.05f);
        Material woodMaterial;
        if(!mats.TryGetValue(woodColor,out woodMaterial)) {
            woodMaterial=new Material(GameShader());
            if(woodMaterial.HasProperty("_Color")) woodMaterial.SetColor("_Color",woodColor);
            if(woodMaterial.HasProperty("_BaseColor")) woodMaterial.SetColor("_BaseColor",woodColor);
            mats[woodColor]=woodMaterial;
        }
        woodMaterial.mainTexture=wood;
        var dark=new Color(.07f,.04f,.035f); var wall=new Color(.13f,.09f,.08f);
        Prim(PrimitiveType.Cube,new(3.5f,-.12f,3.5f),new(8.8f,.2f,8.8f),dark); // рамка доски
        Color brass=new Color(.62f,.39f,.16f);
        foreach(float z in new[]{-.48f,7.48f})
            Prim(PrimitiveType.Cube,new(3.5f,-.005f,z),new(8.15f,.055f,.075f),brass);
        foreach(float x in new[]{-.48f,7.48f})
            Prim(PrimitiveType.Cube,new(x,-.005f,3.5f),new(.075f,.055f,8.15f),brass);
        foreach(float x in new[]{-.48f,7.48f}) foreach(float z in new[]{-.48f,7.48f})
            Prim(PrimitiveType.Sphere,new(x,.045f,z),new(.13f,.08f,.13f),new Color(.85f,.62f,.27f));
        foreach (float z in new[]{-6f,12f}) { // кресла
            Prim(PrimitiveType.Cube,new(3.5f,-2,z),new(4,.5f,2.5f),dark);
            Prim(PrimitiveType.Cube,new(3.5f,0,z<0?z-1:z+1),new(4,5,.4f),dark);
        }
        foreach (float x in new[]{-1.5f,8.5f}) foreach (float z in new[]{-1.5f,8.5f}) Prim(PrimitiveType.Cylinder,new(x,-3,z),new(.7f,2.4f,.7f),dark);
        Prim(PrimitiveType.Cube,new(3.5f,3,16),new(30,22,.5f),wall);
        foreach (float x in new[]{-7f,14f}) Prim(PrimitiveType.Cube,new(x,3,6),new(.5f,22,22),wall);
        Prim(PrimitiveType.Cylinder,new(3.5f,8,3.5f),new(2,.25f,2),dark); // абажур
        for (int i=0;i<4;i++) { // провода
            var l=new GameObject("Wire").AddComponent<LineRenderer>();
            l.transform.SetParent(gameWorld,false);
            l.sharedMaterial=mats[dark]; l.widthMultiplier=.08f; l.positionCount=20;
            for (int j=0;j<20;j++) l.SetPosition(j,new Vector3(-7+j*1.1f,7-i*.7f-Mathf.Sin(j*Mathf.PI/19)*(1+i*.4f),15.5f));
        }
        RenderSettings.fog=true; RenderSettings.fogMode=FogMode.Linear; RenderSettings.fogColor=new Color(.018f,.024f,.035f);
        RenderSettings.fogStartDistance=24; RenderSettings.fogEndDistance=58;
        // Main opponent is built procedurally so the Windows build never depends on a missing prefab.
        CreateOpponent();
    }
    void CreateOpponent() {
        if (opponentRoot) Destroy(opponentRoot.gameObject);
        enemy=null;
        opponentRoot=new GameObject("ProceduralHumanBoss").transform;
        opponentRoot.SetParent(gameWorld,false);
        Color[] coats={new Color(.16f,.055f,.12f),new Color(.19f,.16f,.075f),new Color(.055f,.16f,.19f),new Color(.07f,.065f,.09f)};
        Color[] hairs={new Color(.055f,.035f,.04f),new Color(.12f,.07f,.035f),new Color(.035f,.08f,.1f),new Color(.018f,.018f,.025f)};
        int bossStyle=endless?Random.Range(0,coats.Length):Mathf.Clamp(currentRoom,0,coats.Length-1);
        Color coat=coats[bossStyle];
        Color trim=new Color(.68f,.42f,.18f);
        Color skin=new Color(.63f,.39f,.27f);
        Color hair=hairs[bossStyle];
        // Сидящий человек за столом: корпус, воротник, голова и отдельные черты лица.
        // Layered, articulated costume details for a more readable 3D boss silhouette.
        Prim(PrimitiveType.Cube,new Vector3(3.5f,.82f,10.2f),new Vector3(1.45f,1.55f,.72f),coat,opponentRoot);
        Prim(PrimitiveType.Sphere,new Vector3(2.91f,1.42f,10.15f),new Vector3(.62f,.48f,.62f),coat,opponentRoot);
        Prim(PrimitiveType.Sphere,new Vector3(4.09f,1.42f,10.15f),new Vector3(.62f,.48f,.62f),coat,opponentRoot);
        for(int side=-1;side<=1;side+=2) {
            float sx=3.5f+side*.72f;
            var upper=Prim(PrimitiveType.Capsule,new Vector3(sx,1.05f,9.82f),new Vector3(.24f,.58f,.25f),coat,opponentRoot);
            upper.localRotation=Quaternion.Euler(0,0,side*18);
            var fore=Prim(PrimitiveType.Capsule,new Vector3(3.5f+side*.78f,.58f,9.48f),new Vector3(.19f,.48f,.2f),coat,opponentRoot);
            fore.localRotation=Quaternion.Euler(0,0,-side*12);
            Prim(PrimitiveType.Cylinder,new Vector3(3.5f+side*.78f,.28f,9.43f),new Vector3(.22f,.09f,.22f),trim,opponentRoot);
            Prim(PrimitiveType.Sphere,new Vector3(3.5f+side*.78f,.18f,9.35f),new Vector3(.22f,.13f,.24f),skin,opponentRoot);
            for(int finger=0;finger<3;finger++)
                Prim(PrimitiveType.Capsule,new Vector3(3.5f+side*.78f+(finger-1)*.105f,.08f,9.2f),new Vector3(.045f,.12f,.045f),skin,opponentRoot);
            var shoulderTrim=Prim(PrimitiveType.Cube,new Vector3(sx,1.53f,9.86f),new Vector3(.42f,.075f,.48f),trim,opponentRoot);
            shoulderTrim.localRotation=Quaternion.Euler(0,0,side*12);
        }
        var leftLapel=Prim(PrimitiveType.Cube,new Vector3(3.22f,1.18f,9.79f),new Vector3(.16f,.78f,.055f),trim,opponentRoot);
        leftLapel.localRotation=Quaternion.Euler(0,0,-12);
        var rightLapel=Prim(PrimitiveType.Cube,new Vector3(3.78f,1.18f,9.79f),new Vector3(.16f,.78f,.055f),trim,opponentRoot);
        rightLapel.localRotation=Quaternion.Euler(0,0,12);
        Prim(PrimitiveType.Sphere,new Vector3(3.5f,1.12f,9.73f),new Vector3(.17f,.2f,.07f),new Color(.18f,.72f,1f),opponentRoot);
        for(int button=0;button<3;button++)
            Prim(PrimitiveType.Sphere,new Vector3(3.5f,.78f-button*.22f,9.79f),new Vector3(.045f,.045f,.035f),trim,opponentRoot);
        Prim(PrimitiveType.Capsule,new Vector3(3.5f,1.76f,10.13f),new Vector3(.27f,.34f,.27f),skin,opponentRoot);
        Prim(PrimitiveType.Sphere,new Vector3(3.5f,2.27f,10.04f),new Vector3(.78f,.92f,.64f),skin,opponentRoot);
        Prim(PrimitiveType.Sphere,new Vector3(3.5f,2.73f,10.1f),new Vector3(.82f,.52f,.67f),hair,opponentRoot);
        Prim(PrimitiveType.Sphere,new Vector3(3.13f,2.36f,10.06f),new Vector3(.2f,.47f,.54f),hair,opponentRoot);
        Prim(PrimitiveType.Sphere,new Vector3(3.87f,2.36f,10.06f),new Vector3(.2f,.47f,.54f),hair,opponentRoot);
        // Лицо направлено к шахматной доске и камере.
        Prim(PrimitiveType.Sphere,new Vector3(3.5f,2.08f,9.48f),new Vector3(.13f,.12f,.13f),skin,opponentRoot);
        Color white=new Color(.86f,.79f,.68f);
        for(int side=-1;side<=1;side+=2) {
            float ex=3.5f+side*.19f;
            Prim(PrimitiveType.Sphere,new Vector3(ex,2.34f,9.46f),new Vector3(.105f,.07f,.035f),white,opponentRoot);
            Prim(PrimitiveType.Sphere,new Vector3(ex,2.34f,9.425f),new Vector3(.045f,.055f,.025f),new Color(.11f,.07f,.055f),opponentRoot);
            var brow=Prim(PrimitiveType.Cube,new Vector3(ex,2.47f,9.46f),new Vector3(.22f,.045f,.07f),hair,opponentRoot);
            brow.localRotation=Quaternion.Euler(0,0,side*8);
            Prim(PrimitiveType.Cube,new Vector3(3.5f+side*.53f,1.83f,10.08f),new Vector3(.18f,.28f,.2f),skin,opponentRoot);
        }
        Prim(PrimitiveType.Cube,new Vector3(3.5f,1.91f,9.48f),new Vector3(.36f,.055f,.04f),hair,opponentRoot);
        Prim(PrimitiveType.Cube,new Vector3(3.5f,1.69f,9.47f),new Vector3(.31f,.045f,.045f),new Color(.16f,.045f,.045f),opponentRoot);
        // Воротник, жилет, пуговицы и рукава.
        Prim(PrimitiveType.Cube,new Vector3(3.5f,1.53f,9.78f),new Vector3(.72f,.35f,.16f),trim,opponentRoot);
        Prim(PrimitiveType.Cube,new Vector3(3.5f,.87f,9.79f),new Vector3(.38f,1.05f,.12f),new Color(.055f,.035f,.055f),opponentRoot);
        for(int i=0;i<3;i++) Prim(PrimitiveType.Sphere,new Vector3(3.5f,1.18f-i*.24f,9.69f),new Vector3(.055f,.055f,.035f),trim,opponentRoot);
        // Руки лежат на столе по обе стороны от доски.
        var left=Prim(PrimitiveType.Capsule,new Vector3(2.82f,1.12f,9.73f),new Vector3(.3f,.78f,.31f),coat,opponentRoot);
        left.localRotation=Quaternion.Euler(0,0,-28);
        var right=Prim(PrimitiveType.Capsule,new Vector3(4.18f,1.12f,9.73f),new Vector3(.3f,.78f,.31f),coat,opponentRoot);
        right.localRotation=Quaternion.Euler(0,0,28);
        Prim(PrimitiveType.Sphere,new Vector3(2.7f,.44f,8.92f),new Vector3(.23f,.13f,.28f),skin,opponentRoot);
        Prim(PrimitiveType.Sphere,new Vector3(4.3f,.44f,8.92f),new Vector3(.23f,.13f,.28f),skin,opponentRoot);
        // Кресло с высокой спинкой и металлическими заклёпками.
        Prim(PrimitiveType.Cube,new Vector3(3.5f,.5f,11.42f),new Vector3(2.05f,2.8f,.42f),new Color(.055f,.035f,.055f),opponentRoot);
        for(int side=-1;side<=1;side+=2) {
            Prim(PrimitiveType.Sphere,new Vector3(3.5f+side*.8f,1.45f,11.18f),new Vector3(.09f,.09f,.07f),trim,opponentRoot);
        }
    }
    void Anim(string n) { if (enemy) enemy.SetTrigger(n); }


    Texture2D UiTexture(Color c) {
        var t=new Texture2D(1,1,TextureFormat.RGBA32,false);
        t.SetPixel(0,0,c); t.Apply(); t.hideFlags=HideFlags.HideAndDontSave;
        return t;
    }

    void BuildMenuStyles() {
        uiScreenTintTexture=UiTexture(new Color(.008f,.006f,.02f,.16f));
        uiPanelTexture=UiTexture(new Color(.025f,.018f,.045f,.94f));
        uiButtonTexture=UiTexture(new Color(.09f,.055f,.14f,.95f));
        uiHoverTexture=UiTexture(new Color(.19f,.09f,.27f,.98f));
        uiAccentTexture=UiTexture(new Color(.18f,.48f,.55f,.98f));
        uiDisabledTexture=UiTexture(new Color(.035f,.035f,.05f,.85f));
        Font font=Resources.GetBuiltinResource<Font>("Arial.ttf");
        float uiScale=Mathf.Clamp(Mathf.Min(Screen.width/1600f,Screen.height/900f),.85f,1.55f);
        menuTitleStyle=new GUIStyle { font=font,fontSize=Mathf.RoundToInt(64*uiScale),fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft,normal={textColor=new Color(.91f,.82f,.68f)} };
        menuSubStyle=new GUIStyle { font=font,fontSize=Mathf.RoundToInt(29*uiScale),fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft,wordWrap=true,normal={textColor=new Color(.62f,.86f,.91f)} };
        menuSmallStyle=new GUIStyle { font=font,fontSize=Mathf.RoundToInt(21*uiScale),alignment=TextAnchor.MiddleLeft,wordWrap=true,normal={textColor=new Color(.77f,.76f,.82f)} };
        menuButtonStyle=new GUIStyle { font=font,fontSize=Mathf.RoundToInt(27*uiScale),fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(24,16,10,10) };
        menuButtonStyle.normal.background=uiButtonTexture;
        menuButtonStyle.hover.background=uiHoverTexture;
        menuButtonStyle.active.background=uiAccentTexture;
        menuButtonStyle.normal.textColor=new Color(.9f,.88f,.95f);
        menuButtonStyle.hover.textColor=Color.white;
        cardUiStyle=new GUIStyle(menuButtonStyle);
        cardUiStyle.fontSize=Mathf.RoundToInt(23*uiScale);
        cardUiStyle.alignment=TextAnchor.MiddleCenter;
        cardUiStyle.wordWrap=true;
        cardUiStyle.padding=new RectOffset(10,10,12,12);
        menuDisabledStyle=new GUIStyle(menuButtonStyle);
        menuDisabledStyle.normal.background=uiDisabledTexture;
        menuDisabledStyle.normal.textColor=new Color(.35f,.34f,.4f);
    }

    void BuildMenuEnvironment(MenuPage page) {
        Diag("Building menu environment: "+page);
        if(menuWorld) Destroy(menuWorld.gameObject);
        menuWorld=new GameObject("FrontEndEnvironment").transform;
        Diag("Menu world root created. Page="+page);
        menuDoorPivots.Clear();
        RenderSettings.fog=true;
        RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogColor=new Color(.025f,.018f,.045f);
        RenderSettings.fogStartDistance=13;
        RenderSettings.fogEndDistance=36;
        RenderSettings.ambientLight=new Color(.28f,.22f,.38f);

        Color floor=new Color(.035f,.03f,.055f);
        Color stone=new Color(.085f,.07f,.11f);
        Color trim=new Color(.27f,.16f,.34f);
        Color gold=new Color(.72f,.48f,.19f);
        Prim(PrimitiveType.Cube,new Vector3(5.5f,-1.15f,7),new Vector3(28,.45f,48),floor,menuWorld);
        Prim(PrimitiveType.Cube,new Vector3(-8,4,8),new Vector3(.65f,12,38),stone,menuWorld);
        Prim(PrimitiveType.Cube,new Vector3(19,4,8),new Vector3(.65f,12,38),stone,menuWorld);
        Prim(PrimitiveType.Cube,new Vector3(5.5f,9,25),new Vector3(28,.55f,.6f),stone,menuWorld);
        Prim(PrimitiveType.Cube,new Vector3(5.5f,3.8f,26),new Vector3(28,10,.7f),stone,menuWorld);
        for(int i=0;i<7;i++) {
            float z=-5+i*4.5f;
            foreach(float x in new[]{-5.8f,16.8f}) {
                Prim(PrimitiveType.Cube,new Vector3(x,2.1f,z),new Vector3(1.1f,6.6f,1.2f),stone,menuWorld);
                Prim(PrimitiveType.Cube,new Vector3(x,5.55f,z),new Vector3(1.55f,.28f,1.55f),trim,menuWorld);
                Prim(PrimitiveType.Cube,new Vector3(x,.0f,z),new Vector3(1.45f,.3f,1.45f),trim,menuWorld);
            }
            Prim(PrimitiveType.Cube,new Vector3(5.5f,-.89f,z),new Vector3(25,.035f,.035f),new Color(.12f,.08f,.16f),menuWorld);
        }
        for(int i=0;i<28;i++) {
            float x=-6.5f+(i%7)*4f;
            float z=-3+(i/7)*7f;
            Prim(PrimitiveType.Cube,new Vector3(x,-.89f,z),new Vector3(.045f,.04f,3.7f),new Color(.13f,.08f,.17f),menuWorld);
        }
        // Тусклые фонари и световые частицы создают глубину коридора.
        for(int i=0;i<5;i++) {
            float z=-1+i*5.2f;
            var orb=Prim(PrimitiveType.Sphere,new Vector3(i%2==0?-4.8f:15.8f,4.7f,z),new Vector3(.2f,.55f,.2f),new Color(.35f,.12f,.62f),menuWorld);
            var light=new GameObject("PurpleLantern").AddComponent<Light>();
            light.transform.SetParent(menuWorld,false);
            light.type=LightType.Point; light.color=new Color(.42f,.19f,.82f); light.range=9; light.intensity=2.2f;
            light.transform.position=orb.position;
        }
        for(int i=0;i<35;i++) {
            float x=-3.5f+(i*1.73f)%18f;
            float y=.15f+(i%5)*.72f;
            float z=-1+(i*2.9f)%23f;
            var dust=Prim(PrimitiveType.Sphere,new Vector3(x,y,z),Vector3.one*(.025f+(i%3)*.012f),i%2==0?new Color(.34f,.18f,.52f):new Color(.48f,.34f,.19f),menuWorld);
        }

        if(page==MenuPage.Main || page==MenuPage.Settings) {
            BuildDoor(new Vector3(8.7f,1.15f,17f),3.7f,4.3f,new Color(.28f,.12f,.39f),"THE LAST MOVE",false);
        } else if(page==MenuPage.ModeSelect) {
            BuildDoor(new Vector3(3.1f,1.15f,16f),3.1f,4.1f,new Color(.13f,.42f,.49f),"STORY",false);
            BuildDoor(new Vector3(10.2f,1.15f,16f),3.1f,4.1f,new Color(.43f,.22f,.55f),"ENDLESS",false);
        } else {
            int unlockedRooms=Mathf.Clamp(PlayerPrefs.GetInt("CHESS_ROGUE_STORY_WINS",0)+1,1,StoryRoomCount);
            Color[] glows={new Color(.2f,.48f,.56f),new Color(.34f,.23f,.56f),new Color(.56f,.29f,.19f),new Color(.68f,.48f,.2f)};
            for(int i=0;i<StoryRoomCount;i++) {
                float x=3.8f+i*3.1f;
                BuildDoor(new Vector3(x,1.15f,15.5f),2.65f,4.0f,glows[i],"ROOM "+(i+1),i>=unlockedRooms);
            }
        }
    }

    void BuildDoor(Vector3 center,float width,float height,Color glow,string label,bool locked) {
        Color frame=locked?new Color(.09f,.085f,.11f):new Color(.24f,.16f,.3f);
        float side=.27f;
        Prim(PrimitiveType.Cube,center+new Vector3(-width*.5f-side*.5f,height*.5f,0),new Vector3(side,height+.35f,.42f),frame,menuWorld);
        Prim(PrimitiveType.Cube,center+new Vector3(width*.5f+side*.5f,height*.5f,0),new Vector3(side,height+.35f,.42f),frame,menuWorld);
        Prim(PrimitiveType.Cube,center+new Vector3(0,height+.12f,0),new Vector3(width+.75f,.3f,.48f),frame,menuWorld);
        var hinge=new GameObject("DoorHinge_"+label).transform;
        hinge.SetParent(menuWorld,false);
        hinge.localPosition=new Vector3(center.x-width*.5f,center.y-height*.5f,center.z);
        var leaf=Prim(PrimitiveType.Cube,new Vector3(width*.5f,height*.5f,0),new Vector3(width,height,.22f),locked?new Color(.035f,.035f,.045f):glow*.42f,hinge);
        Prim(PrimitiveType.Cube,new Vector3(width*.5f,height*.5f,-.13f),new Vector3(width*.78f,height*.78f,.035f),locked?new Color(.045f,.045f,.055f):glow*.58f,hinge);
        Prim(PrimitiveType.Cube,new Vector3(width*.5f,height*.5f,-.17f),new Vector3(.06f,height*.62f,.045f),locked?frame:glow,hinge);
        Prim(PrimitiveType.Sphere,new Vector3(width*.84f,height*.5f,-.24f),new Vector3(.13f,.16f,.12f),new Color(.72f,.5f,.22f),hinge);
        Prim(PrimitiveType.Cube,new Vector3(center.x,center.y-height*.5f-.16f,center.z),new Vector3(width+.65f,.3f,.9f),frame,menuWorld);
        var text=new GameObject("DoorTitle").AddComponent<TextMesh>();
        text.text=locked?"ЗАПЕРТО":label;
        text.font=Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize=48; text.characterSize=.075f; text.anchor=TextAnchor.MiddleCenter; text.alignment=TextAlignment.Center;
        text.color=locked?new Color(.3f,.29f,.33f):new Color(.84f,.76f,.62f);
        text.transform.SetParent(menuWorld,false);
        text.transform.localPosition=new Vector3(center.x,center.y+.1f,center.z-.32f);
        text.transform.rotation=cam ? Quaternion.LookRotation(cam.transform.position-text.transform.position) : Quaternion.identity;
        menuDoorPivots.Add(hinge);
        if(!locked) {
            var glowLight=new GameObject("DoorGlow").AddComponent<Light>();
            glowLight.transform.SetParent(menuWorld,false);
            glowLight.type=LightType.Point; glowLight.color=glow; glowLight.range=6; glowLight.intensity=.9f;
            glowLight.transform.position=new Vector3(center.x,center.y,center.z-1.1f);
        }
    }

    void SetMenuPage(MenuPage page) {
        Diag("Menu navigation: "+menuPage+" -> "+page);
        menuPage=page;
        doorOpening=false;
        BuildMenuEnvironment(page);
        camPos=new Vector3(5.5f,4.2f,-18f);
        camLook=new Vector3(5.5f,2.1f,13.5f);
    }

    string CardDescription(int type) {
        switch(type) {
            case 0:return "После обычного хода можно сделать ещё один ход подряд.";
            case 1:return "Уничтожает выбранную пешку, коня, слона или ладью. Король защищён.";
            case 2:return "Противник пропустит свой следующий ход.";
            case 3:return "Перемещает вашу фигуру на свободную клетку. Не наносит взятий.";
            case 4:return "Возвращает пешку на свободную стартовую клетку.";
            case 5:return "Защищает выбранную фигуру от следующего взятия.";
            case 6:return "Следующее взятие принесёт две карты вместо одной.";
            default:return "Превращает выбранную пешку в ферзя.";
        }
    }

    bool FrontButton(Rect r,string text,bool enabled=true) {
        GUI.enabled=enabled;
        bool pressed=GUI.Button(r,text,enabled?menuButtonStyle:menuDisabledStyle);
        GUI.enabled=true;
        return pressed;
    }

    void DrawFrontEnd() {
        GUI.color=Color.white;
        GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),uiScreenTintTexture);
        float sx=Screen.width/1600f, sy=Screen.height/900f;
        float px=48*sx, py=52*sy, pw=490*sx, ph=796*sy;
        GUI.DrawTexture(new Rect(px,py,pw,ph),uiPanelTexture);
        GUI.DrawTexture(new Rect(px,py,5*sx,ph),uiAccentTexture);

        if(menuPage==MenuPage.Main) {
            GUI.Label(new Rect(px+38*sx,py+55*sy,pw-70*sx,82*sy),"CHESS ROGUE",menuTitleStyle);
            GUI.Label(new Rect(px+40*sx,py+139*sy,pw-80*sx,36*sy),"THE LAST MOVE",menuSubStyle);
            GUI.Label(new Rect(px+40*sx,py+205*sy,pw-80*sx,66*sy),"Каждая взятая фигура может изменить правила этой дуэли.",menuSmallStyle);
            float bx=px+36*sx, bw=pw-72*sx, bh=62*sy, gap=17*sy, by=py+334*sy;
            if(FrontButton(new Rect(bx,by,bw,bh),"НОВАЯ ИГРА")) { continueStory=false; PlayerPrefs.SetInt("CHESS_ROGUE_STORY_WINS",0); PlayerPrefs.Save(); SetMenuPage(MenuPage.ModeSelect); }
            bool canContinue=PlayerPrefs.GetInt("CHESS_ROGUE_STORY_WINS",0)>0;
            if(FrontButton(new Rect(bx,by+(bh+gap),bw,bh),"ПРОДОЛЖИТЬ",canContinue)) { continueStory=true; SetMenuPage(MenuPage.StoryRooms); }
            if(FrontButton(new Rect(bx,by+2*(bh+gap),bw,bh),"НАСТРОЙКИ")) SetMenuPage(MenuPage.Settings);
            if(FrontButton(new Rect(bx,by+3*(bh+gap),bw,bh),"ВЫЙТИ ИЗ ИГРЫ")) Application.Quit();
            GUI.Label(new Rect(px+40*sx,py+ph-78*sy,pw-80*sx,30*sy),"ОДИН СТОЛ. ЧЕТЫРЕ ДВЕРИ. НИКАКИХ ГАРАНТИЙ.",menuSmallStyle);
            Rect feature=new Rect(700*sx,165*sy,790*sx,535*sy);
            GUI.DrawTexture(feature,uiPanelTexture);
            GUI.DrawTexture(new Rect(feature.x,feature.y,6*sx,feature.height),uiAccentTexture);
            GUI.Label(new Rect(feature.x+42*sx,feature.y+42*sy,feature.width-80*sx,70*sy),
                "ТВОЙ ХОД. ТВОИ ПРАВИЛА.",menuSubStyle);
            GUI.Label(new Rect(feature.x+42*sx,feature.y+125*sy,feature.width-90*sx,82*sy),
                "Классические шахматы встречаются с тактическими картами и дуэлями против боссов.",
                menuSmallStyle);
            string[] pillars={"01  ШАХМАТЫ","02  КАРТЫ И ЭФФЕКТЫ","03  ЧЕТЫРЕ БОССА"};
            for(int i=0;i<pillars.Length;i++) {
                Rect row=new Rect(feature.x+42*sx,feature.y+(255+i*82)*sy,feature.width-84*sx,62*sy);
                GUI.DrawTexture(row,uiButtonTexture);
                GUI.Label(new Rect(row.x+20*sx,row.y+7*sy,row.width-40*sx,row.height-14*sy),
                    pillars[i],menuSubStyle);
            }
            GUI.Label(new Rect(feature.x+42*sx,feature.y+feature.height-72*sy,feature.width-84*sx,35*sy),
                "THE LAST MOVE  /  CHESS ROGUE",menuSmallStyle);
        }
        else if(menuPage==MenuPage.ModeSelect) {
            GUI.Label(new Rect(px+38*sx,py+55*sy,pw-70*sx,75*sy),"ВЫБЕРИ ПУТЬ",menuTitleStyle);
            GUI.Label(new Rect(px+40*sx,py+150*sy,pw-80*sx,80*sy),"Две двери. Два способа проверить, насколько далеко ты дойдёшь.",menuSmallStyle);
            if(FrontButton(new Rect(px+36*sx,py+330*sy,pw-72*sx,68*sy),"СЮЖЕТ  ›")) StartCoroutine(EnterStoryHall());
            if(FrontButton(new Rect(px+36*sx,py+420*sy,pw-72*sx,68*sy),"БЕСКОНЕЧНАЯ ИГРА  ›")) StartCoroutine(EnterEndlessDoor());
            if(FrontButton(new Rect(px+36*sx,py+ph-105*sy,pw-72*sx,56*sy),"НАЗАД")) SetMenuPage(MenuPage.Main);
        }
        else if(menuPage==MenuPage.StoryRooms) {
            GUI.Label(new Rect(px+38*sx,py+55*sy,pw-70*sx,75*sy),"ЧЕТЫРЕ КОМНАТЫ",menuTitleStyle);
            int unlockedRooms=Mathf.Clamp(PlayerPrefs.GetInt("CHESS_ROGUE_STORY_WINS",0)+1,1,StoryRoomCount);
            GUI.Label(new Rect(px+40*sx,py+150*sy,pw-80*sx,85*sy),
                unlockedRooms==1?"Ключей нет. Открыта только первая дверь. За ней ждёт первый босс.":"Победа над боссом открывает следующую комнату.",
                menuSmallStyle);
            GUI.Label(new Rect(px+40*sx,py+285*sy,pw-80*sx,150*sy),
                "Каждая дверь ведёт к отдельному сопернику. Победа открывает следующую комнату.",
                menuSmallStyle);
            GUI.Label(new Rect(px+40*sx,py+475*sy,pw-80*sx,70*sy),
                "ОТКРЫТО: "+unlockedRooms+" / "+StoryRoomCount,
                menuSubStyle);
            float bx=px+36*sx, bw=pw-72*sx;
            if(FrontButton(new Rect(bx,py+ph-105*sy,bw,56*sy),"НАЗАД")) SetMenuPage(MenuPage.ModeSelect);
        }
        else {
            GUI.Label(new Rect(px+38*sx,py+55*sy,pw-70*sx,75*sy),"НАСТРОЙКИ",menuTitleStyle);
            GUI.Label(new Rect(px+40*sx,py+190*sy,pw-80*sx,35*sy),"ГРОМКОСТЬ",menuSubStyle);
            float vol=AudioListener.volume;
            float next=GUI.HorizontalSlider(new Rect(px+40*sx,py+242*sy,pw-85*sx,26*sy),vol,0,1);
            if(Mathf.Abs(next-vol)>.001f) { AudioListener.volume=next; PlayerPrefs.SetFloat("CHESS_ROGUE_VOLUME",next); }
            GUI.Label(new Rect(px+40*sx,py+300*sy,pw-80*sx,35*sy),"КАЧЕСТВО ГРАФИКИ",menuSubStyle);
            int quality=QualitySettings.GetQualityLevel();
            if(FrontButton(new Rect(px+36*sx,py+350*sy,pw-72*sx,58*sy),"УРОВЕНЬ: "+QualitySettings.names[quality]+"  ›")) {
                int nextQuality=(quality+1)%QualitySettings.names.Length;
                QualitySettings.SetQualityLevel(nextQuality,true);
                PlayerPrefs.SetInt("CHESS_ROGUE_QUALITY",nextQuality);
            }
            if(FrontButton(new Rect(px+36*sx,py+ph-105*sy,pw-72*sx,56*sy),"НАЗАД")) SetMenuPage(MenuPage.Main);
        }
        GUI.color=Color.white;
        if(menuPage==MenuPage.ModeSelect) {
            GUI.Label(new Rect(610*sx,260*sy,800*sx,60*sy),"ВЫБЕРИ ДВЕРЬ",menuSubStyle);
            GUI.Label(new Rect(610*sx,330*sy,370*sx,110*sy),"СЮЖЕТ\nЧетыре комнаты. Первый босс уже ждёт.",menuSmallStyle);
            GUI.Label(new Rect(1050*sx,330*sy,420*sx,110*sy),"БЕСКОНЕЧНАЯ ИГРА\nОдна дуэль за другой. Сложность растёт.",menuSmallStyle);
        }
        if(menuPage==MenuPage.StoryRooms) {
            int unlockedRooms=Mathf.Clamp(PlayerPrefs.GetInt("CHESS_ROGUE_STORY_WINS",0)+1,1,StoryRoomCount);
            GUI.Label(new Rect(590*sx,250*sy,900*sx,70*sy),"ПРОЙДЕНО: "+(unlockedRooms-1)+" / "+StoryRoomCount,menuSubStyle);
            for(int i=0;i<StoryRoomCount;i++) {
                float x=(590+i*225)*sx;
                bool open=i<unlockedRooms;
                Rect roomCard=new Rect(x,330*sy,205*sx,195*sy);
                if(open && GUI.Button(roomCard,GUIContent.none,GUIStyle.none))
                    StartCoroutine(EnterStoryDoor(i));
                GUI.DrawTexture(roomCard,open?uiHoverTexture:uiDisabledTexture);
                GUI.DrawTexture(new Rect(x,330*sy,205*sx,6*sy),uiAccentTexture);
                GUI.Label(new Rect(x+16*sx,350*sy,175*sx,48*sy),"КОМНАТА 0"+(i+1),menuSubStyle);
                string state=open?opponentNames[i]+"\nДОСТУПНА":"ЗАПЕРТО\nПОБЕДИ БОССА";
                GUI.Label(new Rect(x+16*sx,408*sy,175*sx,70*sy),state,menuSmallStyle);
                GUI.Label(new Rect(x+16*sx,490*sy,175*sx,22*sy),open?"НАЖМИ, ЧТОБЫ ВОЙТИ":"СНАЧАЛА ПОБЕДИ",menuSmallStyle);
            }
        }
    }

    IEnumerator RotateDoor(int index) {
        doorOpening=true;
        if(index>=0 && index<menuDoorPivots.Count) {
            Transform hinge=menuDoorPivots[index];
            for(float t=0;t<1;t+=Time.deltaTime*1.25f) {
                hinge.localRotation=Quaternion.Euler(0,-95*Mathf.SmoothStep(0,1,t),0);
                yield return null;
            }
            hinge.localRotation=Quaternion.Euler(0,-95,0);
        }
        doorOpening=false;
    }

    IEnumerator EnterMainDoor() {
        if(doorOpening) yield break;
        yield return RotateDoor(0);
        SetMenuPage(MenuPage.ModeSelect);
    }

    IEnumerator EnterStoryHall() {
        if(doorOpening) yield break;
        yield return RotateDoor(0);
        SetMenuPage(MenuPage.StoryRooms);
    }
    IEnumerator EnterStoryDoor(int roomIndex) {
        if(doorOpening) yield break;
        int unlockedRooms=Mathf.Clamp(PlayerPrefs.GetInt("CHESS_ROGUE_STORY_WINS",0)+1,1,StoryRoomCount);
        if(roomIndex<0 || roomIndex>=unlockedRooms) yield break;
        yield return RotateDoor(roomIndex);
        StartMatch(false,!continueStory,roomIndex);
    }

    IEnumerator EnterEndlessDoor() {
        if(doorOpening) yield break;
        yield return RotateDoor(1);
        StartMatch(true,true);
    }

    void StartMatch(bool endlessMode,bool freshStory,int storyRoomIndex=0) {
        Diag("StartMatch: endless="+endlessMode+"; freshStory="+freshStory+"; room="+storyRoomIndex);
        endless=endlessMode;
        currentRoom=Mathf.Clamp(storyRoomIndex,0,StoryRoomCount-1);
        if(endless) victories=0;
        else if(freshStory) { victories=0; PlayerPrefs.SetInt("CHESS_ROGUE_STORY_WINS",0); PlayerPrefs.Save(); }
        else victories=PlayerPrefs.GetInt("CHESS_ROGUE_STORY_WINS",0);
        continueStory=true;
        pos=Pos.Start(); sel=card=-1; extra=false; busy=false;
        freezeNext=shieldNext=furyNext=false; shieldSquare=-1;
        hand.Clear(); hand.Add(0); hand.Add(1);
        cardsOpen=true; hoverCard=-1;
        for(int i=0;i<cards.Length;i++) cSetActive(i);
        if(menuWorld) menuWorld.gameObject.SetActive(false);
        gameWorld.gameObject.SetActive(true);
        menu=false; msg=endless?"Выживайте как можно дольше":"Первый босс ждёт вашего хода"; engine="";
        Diag("Gameplay started; camera="+(cam?cam.name:"NULL")+"; active shader="+(tiles[0] && tiles[0].GetComponent<Renderer>() ? tiles[0].GetComponent<Renderer>().sharedMaterial.shader.name : "not available"));
        CreateOpponent();
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.26f,.29f,.34f);
        RenderSettings.fog=true; RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogColor=new Color(.018f,.024f,.035f);
        RenderSettings.fogStartDistance=24f; RenderSettings.fogEndDistance=58f;
        cam.enabled=true; cam.cullingMask=~0; cam.fieldOfView=44f;
        cam.nearClipPlane=.1f; cam.farClipPlane=500f;
        camPos=new Vector3(3.5f,10.5f,-8.5f);
        camLook=new Vector3(3.5f,1.1f,4.8f);
        look=camLook;
        cam.transform.position=camPos;
        cam.transform.LookAt(camLook);
        Diag("Gameplay camera reset: pos="+camPos+" look="+camLook+" fov="+cam.fieldOfView+
            "; activeWorld="+gameWorld.gameObject.activeSelf);
        Redraw(); Show();
    }



    void Redraw() {
        for (int i=0;i<64;i++) {
            if (pieces[i]) Destroy(pieces[i].gameObject);
            pieces[i]=null;
            int k=Mathf.Abs(pos.B[i]); if (k==0) continue;
            var c=pos.B[i]>0 ? new Color(.82f,.88f,.91f) : new Color(.42f,.19f,.105f);
            var root=pieces[i]=new GameObject("Piece").transform; root.SetParent(gameWorld,false); root.position=At(i);
            var body=new GameObject("Mesh",typeof(MeshFilter),typeof(MeshRenderer)).transform; body.SetParent(root,false);
            body.GetComponent<MeshFilter>().sharedMesh=meshes[k]??=Pieces.Make(k);
            body.GetComponent<Renderer>().sharedMaterial=tiles[0].GetComponent<Renderer>().sharedMaterial; Paint(body,c);
            if (k==2 && pos.B[i]<0) root.rotation=Quaternion.Euler(0,180,0);
            if (k==4) for (int j=0;j<4;j++) { var q=Quaternion.Euler(0,j*90+45,0); Prim(PrimitiveType.Cube,q*new Vector3(0,.9f,.22f),new(.14f,.14f,.09f),c,root).localRotation=q; }
            if (k==6) { Prim(PrimitiveType.Cube,new(0,1.46f,0),new(.08f,.3f,.08f),c,root); Prim(PrimitiveType.Cube,new(0,1.48f,0),new(.24f,.08f,.08f),c,root); }
            var box=root.gameObject.AddComponent<BoxCollider>(); box.center=new(0,.6f,0); box.size=new(.7f,1.2f,.7f);
        }
    }

    void LateUpdate() {
        float k=1-Mathf.Exp(-3*Time.deltaTime);
        cam.transform.position=Vector3.Lerp(cam.transform.position,camPos,k);
        look=Vector3.Lerp(look,camLook,k); cam.transform.LookAt(look);
        if (opponentRoot) opponentRoot.localPosition=new Vector3(0,Mathf.Sin(Time.time*1.2f)*.018f,0);
        for (int i=0;i<cards.Length;i++) {
            if (i==playing) continue;
            cSetActive(i);
            var c=cards[i]; bool up=card==i || hoverCard==i;
            c.localPosition=Vector3.Lerp(c.localPosition,new Vector3(i*1.05f-2.1f,up?-.82f:-1.15f,up?4.8f:5.1f),k*3);
            c.localRotation=Quaternion.Slerp(c.localRotation,Quaternion.Euler(0,0,up?0:7-14*i),k*3);
            c.localScale=Vector3.Lerp(c.localScale,Vector3.one*(up?1.18f:1),k*3);
        }
    }
    IEnumerator PlayCard(int i) {
        busy=true; playing=i; var c=cards[i];
        for (float t=0;t<1;t+=Time.deltaTime*1.3f) {
            c.localPosition=Vector3.Lerp(c.localPosition,new Vector3(0,0,4),t);
            c.localRotation=Quaternion.Euler(0,Mathf.SmoothStep(0,360,t),0);
            c.localScale=Vector3.one*(t<.7f?1.4f:1.4f*(1-t)/.3f);
            yield return null;
        }
        playing=-1; busy=false;
    }
    IEnumerator HammerFx() { yield return PlayCard(1); Redraw(); yield return Enemy(); }

    void Show() {
        var l=pos.Legal();
        for (int i=0;i<64;i++) Paint(tiles[i], i==sel || l.Exists(m=>m.From==sel&&m.To==i) ? new Color(.1f,.85f,1f) : TileColor(i));
    }

    void Update() {
        if (uiClickConsumed) { uiClickConsumed=false; return; }
        if (menu) {
            if (!doorOpening && Input.GetMouseButtonDown(0) &&
                Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition),out var doorHit,100f)) {
                for (int i=0;i<menuDoorPivots.Count;i++) {
                    if (!doorHit.transform.IsChildOf(menuDoorPivots[i])) continue;
                    if (menuPage==MenuPage.Main && i==0) StartCoroutine(EnterMainDoor());
                    else if (menuPage==MenuPage.ModeSelect && i==0) StartCoroutine(EnterStoryHall());
                    else if (menuPage==MenuPage.ModeSelect && i==1) StartCoroutine(EnterEndlessDoor());
                    else if (menuPage==MenuPage.StoryRooms) StartCoroutine(EnterStoryDoor(i));
                    break;
                }
            }
            return;
        }
        if (busy) return;
        hoverCard=-1;
        if(cardsOpen && Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition),out var hoverHit)) {
            for(int i=0;i<cards.Length;i++)
                if(i<hand.Count && hoverHit.transform.IsChildOf(cards[i])) { hoverCard=i; break; }
        }
        if (!Input.GetMouseButtonDown(0) || pos.Result()!=null) return;
        if (!Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition),out var hit)) return;
        for (int i=0;i<cards.Length;i++) if (i<hand.Count && hit.transform.parent==cards[i]) { TapCard(i); return; }
        int x=Mathf.RoundToInt(hit.point.x), z=Mathf.RoundToInt(hit.point.z);
        if (x<0||x>7||z<0||z>7) return;
        int sq=z*8+x;
        if (card>=0 && hand[card]==1) { Hammer(sq); return; }
        if (card>=0 && hand[card]==3) {
            if (sel<0 && pos.B[sq]>0) { sel=sq; msg="Выберите пустую клетку для телепорта"; Show(); return; }
            if (sel>=0 && pos.B[sq]==0) {
                if(Mathf.Abs(pos.B[sel])==6) { msg="Короля нельзя перемещать картой"; return; }
                var moved=pos.Clone();
                moved.B[sq]=moved.B[sel]; moved.B[sel]=0; moved.White=false;
                if(moved.InCheck(true)) { msg="Нельзя оставлять своего короля под шахом"; return; }
                pos=moved; ConsumeCard(card);
                sel=-1; Redraw(); Show(); StartCoroutine(Enemy()); return;
            }
        }
        if (card>=0 && hand[card]==5) {
            if (pos.B[sq]>0) { shieldSquare=sq; shieldNext=true; ConsumeCard(card); sel=-1; msg="Щит установлен"; Show(); }
            return;
        }
        if (card>=0 && hand[card]==7) {
            if (pos.B[sq]==1) { pos.B[sq]=5; ConsumeCard(card); card=-1; Redraw(); Show(); msg="Пешка переродилась в ферзя"; StartCoroutine(Enemy()); }
            return;
        }
        var moves=pos.Legal(); int j=moves.FindIndex(m=>m.From==sel&&m.To==sq);
        if (j>=0) StartCoroutine(Turn(moves[j]));
        else { card=-1; sel=pos.B[sq]>0?sq:-1; Show(); }
    }

    // первый тап поднимает карту, второй разыгрывает
    void TapCard(int slot) {
        sel=-1;
        if (card==slot) { card=-1; msg="Ваш ход"; return; }
        card=slot;
        int type=hand[slot];
        if (type==0) { extra=true; StartCoroutine(PlayCard(slot)); ConsumeCard(slot); card=-1; msg="Двойной ход активирован"; }
        else if (type==1) msg="Выберите фигуру противника для удара";
        else if (type==2) { freezeNext=true; StartCoroutine(PlayCard(slot)); ConsumeCard(slot); card=-1; msg="Следующий ход противника заморожен"; }
        else if (type==3) msg="Выберите свою фигуру, затем пустую клетку";
        else if (type==4) {
            int target=-1; for(int f=0;f<8;f++) if(pos.B[8+f]==0){target=8+f;break;}
            if(target>=0){pos.B[target]=1; ConsumeCard(slot); StartCoroutine(PlayCard(slot)); Redraw(); msg="Пешка возвращена на доску";}
            else msg="Нет свободной клетки для пешки";
            card=-1;
        }
        else if (type==5) msg="Выберите свою фигуру для защиты";
        else if (type==6) { furyNext=true; StartCoroutine(PlayCard(slot)); ConsumeCard(slot); card=-1; msg="Ярость: следующее взятие даст две карты"; }
        else if (type==7) msg="Выберите свою пешку для превращения в ферзя";
        Show();
    }

    void cSetActive(int i) {
        bool active=cardsOpen && i<hand.Count;
        if(cards[i].gameObject.activeSelf!=active) cards[i].gameObject.SetActive(active);
        if(!active) return;
        int type=hand[i];
        if(cardTexts[i]) {
            cardTexts[i].text=CardSymbols[type]+"\n"+CardNames[type].Replace("\n"," ");
            cardTexts[i].color=new Color(.96f,.9f,.79f);
        }
        if(cardFaces[i]) Paint(cardFaces[i],Color.Lerp(new Color(.025f,.018f,.04f),CardTint(type),.24f));
        if(cardAccents[i]) Paint(cardAccents[i],CardTint(type));
    }

    void ConsumeCard(int slot) {
        if(slot<0 || slot>=hand.Count) return;
        hand.RemoveAt(slot);
        if(card>=hand.Count) card=-1;
        for(int i=0;i<cards.Length;i++) cSetActive(i);
    }

    void GainCard(int capturedValue) {
        if(hand.Count>=cards.Length) { msg="Рука полна — награда потеряна"; return; }
        int[] pool = capturedValue>=5 ? new[]{0,2,3,4,5,6,7,7}
            : capturedValue>=3 ? new[]{0,1,2,3,4,5,6,7}
            : new[]{0,1,1,2,4,5,6};
        int type=pool[Random.Range(0,pool.Length)];
        hand.Add(type);
        for(int i=0;i<cards.Length;i++) cSetActive(i);
        msg="Получена карта: "+CardNames[type].Replace("\\n"," ");
    }

    void Hammer(int sq) {
        int k=-pos.B[sq]; int slot=card; card=-1;
        var p=pos.Clone(); p.RemovePieceAt(sq); p.White=false;
        if (k<1 || k>4 || p.InCheck(true)) { msg="Эту фигуру нельзя разбить"; Show(); return; }
        pos=p; extra=false; ConsumeCard(slot); StartCoroutine(HammerFx());
    }

    IEnumerator Slide(Move m) {
        busy=true;
        var a=pieces[m.From]; var victim=pieces[m.To];
        for (float t=0;t<1;t+=Time.deltaTime*3) {
            a.position=Vector3.Lerp(At(m.From),At(m.To),Mathf.SmoothStep(0,1,t))+Vector3.up*Mathf.Sin(t*Mathf.PI)*.6f;
            if (victim) victim.localScale=Vector3.one*(1-t);
            yield return null;
        }
        int capturedValue=Mathf.Abs(pos.B[m.To]);
        if(Mathf.Abs(pos.B[m.From])==1 && m.To==pos.Ep) capturedValue=1;
        bool captured=capturedValue>0;
        pos=pos.Make(m); sel=card=-1; Redraw(); Show();
        if(captured) {
            GainCard(capturedValue);
            if(furyNext) { furyNext=false; GainCard(capturedValue); }
        }
    }

    IEnumerator Turn(Move m) {
        yield return Slide(m); Anim("React");
        if (extra) {
            extra=false;
            if (!pos.InCheck(false)) {
                pos.White=true; // En-passant право сохраняется до следующего фактического хода.
                if (pos.Legal().Count>0) { msg="Второй ход"; busy=false; yield break; }
                pos.White=false;
            }
        }
        yield return Enemy();
    }

    IEnumerator Enemy() {
        busy=true;
        if (pos.Result()==null && freezeNext) {
            freezeNext=false;
            pos.White=true;
            pos.Ep=-1;
            msg="Противник пропустил ход";
        } else if (pos.Result()==null) {
            msg="Соперник думает…"; Anim("Think");
            if (enemy) { camPos=new(3.5f,6,1); camLook=new(3.5f,2.5f,10.5f); }
            yield return new WaitForSeconds(.8f);
            Move? best=null;
            yield return fish.Think(pos,hand,m=>best=m);
            engine=best.HasValue ? "ИИ: Stockfish 19 • учёт карт" : "ИИ: резервный minimax ("+fish.Error+")";
            camPos=new(3.5f,11,-5); camLook=new(3.5f,0,3);
            Move chosen=best ?? pos.Best(Depth);
            if(shieldNext && chosen.To==shieldSquare) {
                bool blackInCheck=pos.InCheck(false);
                shieldNext=false; shieldSquare=-1;
                if(blackInCheck) yield return Slide(chosen);
                else {
                    pos.White=true;
                    pos.Ep=-1;
                    msg="Щит отразил атаку!";
                }
            } else yield return Slide(chosen);
        }
        msg=pos.Result() ?? (pos.InCheck(true) ? "Шах!" : "Ваш ход");
        if (msg.Contains("Победа")) {
            Anim("Lose");
            if(!endless) {
                victories=Mathf.Max(PlayerPrefs.GetInt("CHESS_ROGUE_STORY_WINS",0),currentRoom+1);
                PlayerPrefs.SetInt("CHESS_ROGUE_STORY_WINS",victories);
            } else victories++;
            PlayerPrefs.Save();
        }
        Show(); busy=false;
    }

    void CloseCards() {
        cardsOpen=false;
        hoverCard=-1;
        card=-1;
        for(int i=0;i<cards.Length;i++) cSetActive(i);
    }

    GUIStyle Hud(int size, FontStyle weight, TextAnchor align, Color color) {
        float scale=Mathf.Clamp(Mathf.Min(Screen.width/1600f,Screen.height/900f),.8f,1.4f);
        return new GUIStyle(GUI.skin.label) { font=Resources.GetBuiltinResource<Font>("Arial.ttf"),
            fontSize=Mathf.RoundToInt(size*scale), fontStyle=weight, alignment=align, wordWrap=true,
            normal={textColor=color} };
    }

    Color CardTint(int type) {
        Color[] palette={new Color(.12f,.48f,.55f),new Color(.68f,.25f,.16f),new Color(.3f,.36f,.7f),
            new Color(.48f,.28f,.68f),new Color(.25f,.55f,.36f),new Color(.25f,.48f,.66f),
            new Color(.76f,.36f,.12f),new Color(.67f,.48f,.2f)};
        return palette[Mathf.Clamp(type,0,palette.Length-1)];
    }

    void DrawCard(int slot, Rect r) {
        int type=hand[slot]; Color tint=CardTint(type);
        GUI.color=new Color(.008f,.006f,.018f,.96f);
        GUI.DrawTexture(new Rect(r.x+5,r.y+7,r.width,r.height),uiPanelTexture);
        GUI.color=new Color(.035f,.025f,.06f,1f); GUI.DrawTexture(r,uiButtonTexture);
        GUI.color=tint; GUI.DrawTexture(new Rect(r.x,r.y,r.width,6),uiAccentTexture);
        GUI.color=selectedCardColor(slot);
        GUI.DrawTexture(new Rect(r.x-2,r.y-2,r.width+4,3),uiAccentTexture);
        GUI.color=Color.white;
        string[] symbols={"Ⅱ","✦","❄","↗","♟","◇","⚡","♛"};
        GUI.Label(new Rect(r.x+8,r.y+13,r.width-16,48),symbols[type],
            Hud(34,FontStyle.Bold,TextAnchor.MiddleCenter,Color.Lerp(Color.white,tint,.3f)));
        GUI.Label(new Rect(r.x+9,r.y+63,r.width-18,45),CardNames[type].Replace("\\n"," "),
            Hud(16,FontStyle.Bold,TextAnchor.MiddleCenter,new Color(.95f,.86f,.69f)));
        GUI.Label(new Rect(r.x+13,r.y+112,r.width-26,r.height-145),CardDescription(type),
            Hud(12,FontStyle.Normal,TextAnchor.UpperCenter,new Color(.77f,.77f,.83f)));
        GUI.Label(new Rect(r.x+8,r.yMax-26,r.width-16,18),"КАРТА 0"+(slot+1),
            Hud(10,FontStyle.Bold,TextAnchor.MiddleCenter,new Color(.5f,.72f,.76f)));
        if(GUI.Button(r,GUIContent.none,GUIStyle.none)) { uiClickConsumed=true; TapCard(slot); }
    }

    Color selectedCardColor(int slot) => card==slot ? new Color(.4f,.95f,1f,.95f) : new Color(.28f,.25f,.34f,.7f);

    void DrawGameOverlay() {
        float s=Mathf.Clamp(Mathf.Min(Screen.width/1600f,Screen.height/900f),.72f,1.45f);
        float m=24*s, header=88*s;
        GUI.color=new Color(.012f,.009f,.024f,.9f);
        GUI.DrawTexture(new Rect(m,m,Screen.width-2*m,header),uiPanelTexture);
        GUI.color=new Color(.3f,.8f,.85f,1); GUI.DrawTexture(new Rect(m,m,5*s,header),uiAccentTexture);
        GUI.color=Color.white;
        GUI.Label(new Rect(m+22*s,m+8*s,420*s,38*s),"CHESS  /  ROGUE",
            Hud(26,FontStyle.Bold,TextAnchor.MiddleLeft,new Color(.93f,.84f,.69f)));
        GUI.Label(new Rect(m+23*s,m+48*s,520*s,25*s),
            (endless?"БЕСКОНЕЧНЫЙ РЕЖИМ":"СЮЖЕТ • КОМНАТА "+(currentRoom+1))+"     /     ПОБЕДЫ: "+victories,
            Hud(13,FontStyle.Bold,TextAnchor.MiddleLeft,new Color(.58f,.8f,.82f)));
        float rightW=Mathf.Min(520*s,Screen.width*.4f);
        GUI.Label(new Rect(Screen.width-m-rightW,m+8*s,rightW,34*s),
            opponentNames[endless?victories%opponentNames.Length:currentRoom].ToUpperInvariant(),
            Hud(19,FontStyle.Bold,TextAnchor.MiddleRight,new Color(.9f,.75f,.56f)));
        GUI.Label(new Rect(Screen.width-m-rightW,m+44*s,rightW,28*s),msg,
            Hud(13,FontStyle.Normal,TextAnchor.MiddleRight,new Color(.76f,.76f,.82f)));

        Rect hint=new Rect(m,m+header+12*s,Mathf.Min(350*s,Screen.width*.27f),75*s);
        GUI.color=new Color(.012f,.009f,.024f,.82f); GUI.DrawTexture(hint,uiPanelTexture); GUI.color=Color.white;
        GUI.Label(new Rect(hint.x+15*s,hint.y+8*s,hint.width-30*s,25*s),
            pos.White?"ВАШ ХОД":"ХОД СОПЕРНИКА",
            Hud(16,FontStyle.Bold,TextAnchor.MiddleLeft,pos.White?new Color(.4f,.84f,.9f):new Color(.9f,.58f,.42f)));
        GUI.Label(new Rect(hint.x+15*s,hint.y+35*s,hint.width-30*s,32*s),
            card>=0?"Выбрана карта: "+CardNames[hand[card]].Replace("\\n"," "):"Выберите фигуру на доске.",
            Hud(11,FontStyle.Normal,TextAnchor.MiddleLeft,new Color(.76f,.76f,.82f)));

        float handLabelW=Mathf.Min(620*s,Screen.width*.65f);
        GUI.Label(new Rect((Screen.width-handLabelW)*.5f,Screen.height*.56f,handLabelW,26*s),
            "ВАША РУКА   /   "+hand.Count+" ИЗ "+cards.Length+"     •     НАВЕДИТЕ НА КАРТУ",
            Hud(12,FontStyle.Bold,TextAnchor.MiddleCenter,new Color(.72f,.84f,.88f)));

        if(GUI.Button(new Rect(m,Screen.height-62*s,130*s,42*s),"В МЕНЮ",menuButtonStyle)) {
            CloseCards(); menu=true; menuPage=MenuPage.Main; gameWorld.gameObject.SetActive(false);
            BuildMenuEnvironment(MenuPage.Main); camPos=new Vector3(5.5f,4.2f,-18f); camLook=new Vector3(5.5f,2.1f,13.5f);
        }
        GUI.Label(new Rect(Screen.width-m-320*s,Screen.height-58*s,320*s,28*s),
            "ЛКМ — ХОД  •  КЛИК ПО КАРТЕ — ПРИМЕНИТЬ",
            Hud(10,FontStyle.Bold,TextAnchor.MiddleRight,new Color(.58f,.6f,.67f)));
    }

    void OnGUI() {
        GUI.color=Color.white;
        if(menu) { DrawFrontEnd(); return; }
        if(pos.Result()!=null) {
            GUI.color=new Color(.012f,.009f,.025f,.94f);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),uiScreenTintTexture);
            Rect panel=new Rect(Screen.width*.22f,Screen.height*.18f,Screen.width*.56f,Screen.height*.64f);
            GUI.color=Color.white; GUI.DrawTexture(panel,uiPanelTexture);
            bool won=pos.Result().Contains("Победа");
            GUI.Label(new Rect(panel.x+30,panel.y+38,panel.width-60,78),won?"ПОБЕДА":"ПАРТИЯ ОКОНЧЕНА",
                Hud(38,FontStyle.Bold,TextAnchor.MiddleCenter,new Color(.93f,.82f,.66f)));
            GUI.Label(new Rect(panel.x+50,panel.y+135,panel.width-100,90),
                won?"Соперник повержен.":"Мат или пат. Попробуйте другую тактику.",
                Hud(20,FontStyle.Normal,TextAnchor.MiddleCenter,new Color(.77f,.79f,.83f)));
            bool complete=won&&!endless&&PlayerPrefs.GetInt("CHESS_ROGUE_STORY_WINS",0)>=StoryRoomCount;
            if(GUI.Button(new Rect(panel.x+panel.width*.18f,panel.y+panel.height*.62f,panel.width*.64f,58),
                won&&!endless?"К СЛЕДУЮЩЕЙ КОМНАТЕ":"СЫГРАТЬ ЕЩЁ",menuButtonStyle)) {
                if(won&&!endless) { CloseCards(); continueStory=true; menu=true; gameWorld.gameObject.SetActive(false); SetMenuPage(complete?MenuPage.Main:MenuPage.StoryRooms); }
                else StartMatch(endless,false,currentRoom);
            }
            if(GUI.Button(new Rect(panel.x+panel.width*.18f,panel.y+panel.height*.78f,panel.width*.64f,52),"ГЛАВНОЕ МЕНЮ",menuButtonStyle)) {
                CloseCards(); menu=true; gameWorld.gameObject.SetActive(false); SetMenuPage(MenuPage.Main);
            }
            return;
        }
        DrawGameOverlay();
    }

}
