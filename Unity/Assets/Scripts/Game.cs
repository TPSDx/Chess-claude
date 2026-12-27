using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Game : MonoBehaviour {
    const int Depth = 3; // сложность ИИ
    Pos pos = Pos.Start();
    readonly Transform[] pieces = new Transform[64], tiles = new Transform[64], cards = new Transform[5];
    readonly Dictionary<Color,Material> mats = new();
    int sel=-1, card=-1; bool busy, extra, menu=true, endless; int victories; string msg="Ваш ход";
    readonly List<int> hand = new List<int>{0,1};
    readonly TextMesh[] cardTexts = new TextMesh[5];
    bool freezeNext, shieldNext, furyNext;
    int shieldSquare=-1;
    static readonly string[] CardNames={"ДВОЙНОЙ\nХОД","МОЛОТ","ЗАМОРОЗКА","ТЕЛЕПОРТ","ВОЗРОЖДЕНИЕ","ЩИТ","ЯРОСТЬ","ПЕРЕРОЖДЕНИЕ"};
    Camera cam;
    Transform opponentRoot;
    readonly string[] opponentNames={"Смотритель","Механик","Старый шахтёр","Карточный шулер","Хозяин клуба"};


    static Vector3 At(int i) => new Vector3(i%8,0,i/8);
    static Color TileColor(int i) => (i%8+i/8)%2==0 ? new Color(.035f,.025f,.09f) : new Color(.12f,.07f,.22f);

    static Shader GameShader() {
        return Shader.Find("Universal Render Pipeline/Lit")
            ?? Shader.Find("Standard")
            ?? Shader.Find("Unlit/Color")
            ?? Shader.Find("Sprites/Default");
    }

    void Paint(Transform t, Color c) {
        var r=t.GetComponent<Renderer>();
        if (!mats.TryGetValue(c,out var m)) {
            m=new Material(GameShader());
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",c);
            if (m.HasProperty("_Color")) m.SetColor("_Color",c);
            if (m.HasProperty("_EmissionColor")) {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor",c*0.22f);
            }
            m.renderQueue=3000;
            mats[c]=m;
        }
        r.sharedMaterial=m;
    }
    Transform Prim(PrimitiveType type, Vector3 p, Vector3 s, Color c, Transform parent=null) {
        var t=GameObject.CreatePrimitive(type).transform;
        t.SetParent(parent,false); t.localPosition=p; t.localScale=s; Paint(t,c);
        return t;
    }

    void Start() {
        Application.targetFrameRate=60; Screen.orientation=ScreenOrientation.LandscapeLeft;
        long perft3=pos.Perft(3);
        Debug.Log("perft(3)="+perft3+" (ожидается 8902)");
        if (perft3!=8902) Debug.LogError("Chess move generator Perft(3) mismatch: "+perft3);
        cam = Camera.main;
        if (!cam) { var cameraObject=new GameObject("Main Camera"); cameraObject.tag="MainCamera"; cam=cameraObject.AddComponent<Camera>(); }
        cam.transform.position=new Vector3(3.5f,8,-13);
        cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(.012f,.008f,.035f);
        cam.fieldOfView=Camera.HorizontalToVerticalFieldOfView(42,cam.aspect);
        foreach (var l in FindObjectsOfType<Light>()) l.enabled=false;
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.22f,.12f,.34f);
        var lamp=new GameObject("Lamp").AddComponent<Light>();
        lamp.type=LightType.Point; lamp.range=30; lamp.intensity=8; lamp.color=new Color(.55f,.28f,1f);
        lamp.shadows=LightShadows.None; lamp.transform.position=new Vector3(3.5f,6,3.5f);

        Prim(PrimitiveType.Cube,new Vector3(3.5f,-.4f,3.5f),new Vector3(11,.5f,11),new Color(.035f,.018f,.08f));
        for (int i=0;i<64;i++) tiles[i]=Prim(PrimitiveType.Cube,At(i)+Vector3.down*.1f,new Vector3(1,.2f,1),TileColor(i));
        Scenery();
        var font=Resources.GetBuiltinResource<Font>("Arial.ttf");
        for (int i=0;i<cards.Length;i++) {
            var c=cards[i]=new GameObject("Card").transform; c.SetParent(cam.transform,false);
            c.localPosition=new Vector3(i*1.05f-2.1f,-3.35f,5);
            Prim(PrimitiveType.Cube,Vector3.zero,new Vector3(.92f,1.35f,.025f),new Color(.12f,.035f,.24f),c);
            var t=cardTexts[i]=new GameObject("Text").AddComponent<TextMesh>(); t.transform.SetParent(c,false);
            t.transform.localPosition=new Vector3(0,0,-.05f);
            t.font=font; t.GetComponent<Renderer>().sharedMaterial=font.material;
            t.text=i<hand.Count?CardNames[hand[i]]:""; t.anchor=TextAnchor.MiddleCenter; t.alignment=TextAlignment.Center;
            t.fontSize=34; t.characterSize=.04f;
            c.gameObject.SetActive(i<hand.Count);
        }
        Redraw();
    }

    readonly Mesh[] meshes=new Mesh[7];
    Vector3 camPos=new(3.5f,11,-5), camLook=new(3.5f,0,3), look=new(3.5f,2,9);
    Animator enemy; Stockfish fish; Texture2D grain; int playing=-1; string engine="";

    void Scenery() {
        fish=new Stockfish();
        var wood=new Texture2D(128,128);
        for (int x=0;x<128;x++) for (int y=0;y<128;y++) wood.SetPixel(x,y,Color.white*(.5f+Mathf.PerlinNoise(x*.15f,y*.01f)*.8f));
        wood.Apply(); mats[new Color(.18f,.07f,.05f)].mainTexture=wood;
        var dark=new Color(.07f,.04f,.035f); var wall=new Color(.13f,.09f,.08f);
        Prim(PrimitiveType.Cube,new(3.5f,-.12f,3.5f),new(8.8f,.2f,8.8f),dark); // рамка доски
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
            l.sharedMaterial=mats[dark]; l.widthMultiplier=.08f; l.positionCount=20;
            for (int j=0;j<20;j++) l.SetPosition(j,new Vector3(-7+j*1.1f,7-i*.7f-Mathf.Sin(j*Mathf.PI/19)*(1+i*.4f),15.5f));
        }
        RenderSettings.fog=true; RenderSettings.fogMode=FogMode.Linear; RenderSettings.fogColor=Color.black;
        RenderSettings.fogStartDistance=16; RenderSettings.fogEndDistance=36;
        // Модель противника: префаб Assets/Resources/Opponent с триггерами Think, React, Lose
        var prefab=Resources.Load<GameObject>("Opponent");
        if (prefab) enemy=Instantiate(prefab,new Vector3(3.5f,-3,10.5f),Quaternion.Euler(0,180,0)).GetComponentInChildren<Animator>();
        else CreateOpponent();
    }
    void CreateOpponent() {
        if (opponentRoot) Destroy(opponentRoot.gameObject);
        opponentRoot=new GameObject("ProceduralOpponent").transform;
        Color[] coats={
            new Color(.16f,.12f,.1f), new Color(.18f,.22f,.24f),
            new Color(.34f,.19f,.1f), new Color(.2f,.08f,.18f),
            new Color(.08f,.07f,.09f)
        };
        Color coat=coats[endless ? victories%coats.Length : Mathf.Min(victories,coats.Length-1)];
        Color hood=Color.Lerp(coat,Color.black,.35f);
        Prim(PrimitiveType.Capsule,new Vector3(3.5f,.55f,10f),new Vector3(1.65f,1.35f,1.0f),coat,opponentRoot);
        Prim(PrimitiveType.Sphere,new Vector3(3.5f,2.0f,10f),new Vector3(1.05f,1.2f,.95f),hood,opponentRoot);
        Prim(PrimitiveType.Sphere,new Vector3(3.5f,1.95f,9.53f),new Vector3(.66f,.5f,.12f),new Color(.23f,.18f,.15f),opponentRoot);
        Color eye=new Color(.9f,.55f,.2f);
        Prim(PrimitiveType.Cube,new Vector3(3.28f,2.04f,9.405f),new Vector3(.13f,.045f,.025f),eye,opponentRoot);
        Prim(PrimitiveType.Cube,new Vector3(3.72f,2.04f,9.405f),new Vector3(.13f,.045f,.025f),eye,opponentRoot);
        var left=Prim(PrimitiveType.Capsule,new Vector3(2.55f,.15f,9.05f),new Vector3(.38f,1.15f,.38f),coat,opponentRoot);
        var right=Prim(PrimitiveType.Capsule,new Vector3(4.45f,.15f,9.05f),new Vector3(.38f,1.15f,.38f),coat,opponentRoot);
        left.localRotation=Quaternion.Euler(0,0,-13); right.localRotation=Quaternion.Euler(0,0,13);
        Prim(PrimitiveType.Cube,new Vector3(3.5f,1.08f,9.47f),new Vector3(.42f,.08f,.08f),eye,opponentRoot);
    }
    void Anim(string n) { if (enemy) enemy.SetTrigger(n); }

    void Redraw() {
        for (int i=0;i<64;i++) {
            if (pieces[i]) Destroy(pieces[i].gameObject);
            pieces[i]=null;
            int k=Mathf.Abs(pos.B[i]); if (k==0) continue;
            var c=pos.B[i]>0 ? new Color(.45f,.85f,1f) : new Color(.13f,.08f,.22f);
            var root=pieces[i]=new GameObject("Piece").transform; root.position=At(i);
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
        if (opponentRoot) opponentRoot.localPosition=new Vector3(0,Mathf.Sin(Time.time*1.2f)*.025f,0);
        for (int i=0;i<cards.Length;i++) {
            if (i==playing) continue;
            cSetActive(i);
            var c=cards[i]; bool up=card==i;
            c.localPosition=Vector3.Lerp(c.localPosition,new Vector3(i*1.05f-2.1f,up?-2.55f:-3.35f,up?4.6f:5),k*3);
            c.localRotation=Quaternion.Slerp(c.localRotation,Quaternion.Euler(0,0,up?0:7-14*i),k*3);
            c.localScale=Vector3.Lerp(c.localScale,Vector3.one*(up?1.25f:1),k*3);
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
        if (menu || busy || !Input.GetMouseButtonDown(0)) return;
        if (pos.Result()!=null) return;
        if (!Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition),out var hit)) return;
        for (int i=0;i<cards.Length;i++) if (i<hand.Count && hit.transform.parent==cards[i]) { TapCard(i); return; }
        int x=Mathf.RoundToInt(hit.point.x), z=Mathf.RoundToInt(hit.point.z);
        if (x<0||x>7||z<0||z>7) return;
        int sq=z*8+x;
        if (card>=0 && hand[card]==1) { Hammer(sq); return; }
        if (card>=0 && hand[card]==3) {
            if (sel<0 && pos.B[sq]>0) { sel=sq; msg="Выберите пустую клетку для телепорта"; Show(); return; }
            if (sel>=0 && pos.B[sq]==0) {
                pos.B[sq]=pos.B[sel]; pos.B[sel]=0; ConsumeCard(card);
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
        bool active=i<hand.Count;
        if(cards[i].gameObject.activeSelf!=active) cards[i].gameObject.SetActive(active);
        if(active && cardTexts[i]) cardTexts[i].text=CardNames[hand[i]];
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
            freezeNext=false; msg="Противник пропустил ход";
        } else if (pos.Result()==null) {
            msg="Соперник думает…"; Anim("Think");
            if (enemy) { camPos=new(3.5f,6,1); camLook=new(3.5f,2.5f,10.5f); }
            yield return new WaitForSeconds(.8f);
            Move? best=null;
            yield return fish.Think(pos,m=>best=m);
            engine=best.HasValue ? "ИИ: Stockfish" : "ИИ: запасной minimax ("+fish.Error+")";
            camPos=new(3.5f,11,-5); camLook=new(3.5f,0,3);
            Move chosen=best ?? pos.Best(Depth);
            if(shieldNext && chosen.To==shieldSquare) {
                shieldNext=false; shieldSquare=-1;
                msg="Щит отразил атаку!";
            } else yield return Slide(chosen);
        }
        msg=pos.Result() ?? (pos.InCheck(true) ? "Шах!" : "Ваш ход");
        if (msg.Contains("Победа")) { Anim("Lose"); victories++; }
        Show(); busy=false;
    }

    void OnGUI() {
        GUI.skin.label.fontSize=Screen.width/24;
        GUI.skin.label.alignment=TextAnchor.UpperCenter;
        if (menu) {
            GUI.color=new Color(.035f,.025f,.025f,.97f);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color=new Color(.9f,.76f,.58f);
            GUI.Label(new Rect(0,Screen.height*.16f,Screen.width,Screen.height*.12f),"CHESS ROGUE");
            GUI.color=Color.white;
            GUI.Label(new Rect(0,Screen.height*.29f,Screen.width,Screen.height*.08f),"ПОСЛЕДНИЙ ХОД");
            float x=Screen.width*.12f, w=Screen.width*.76f;
            if (GUI.Button(new Rect(x,Screen.height*.52f,w,Screen.height*.1f),"СЮЖЕТ")) { endless=false; menu=false; msg="Первый соперник ждёт вас"; if (!enemy) CreateOpponent(); }
            if (GUI.Button(new Rect(x,Screen.height*.66f,w,Screen.height*.1f),"БЕСКОНЕЧНЫЙ РЕЖИМ")) { endless=true; victories=0; menu=false; msg="Выживайте как можно дольше"; if (!enemy) CreateOpponent(); }
            return;
        }
        if (pos.Result()!=null) {
            GUI.color=new Color(.03f,.02f,.02f,.96f);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color=Color.white;
            bool won=pos.Result().Contains("Победа");
            bool storyComplete=won&&!endless&&victories>=opponentNames.Length;
            GUI.Label(new Rect(0,Screen.height*.3f,Screen.width,Screen.height*.1f),storyComplete?"ХОЗЯИН КЛУБА ПОБЕЖДЁН":won?"ПОБЕДА":"ПАРТИЯ ОКОНЧЕНА");
            GUI.Label(new Rect(0,Screen.height*.42f,Screen.width,Screen.height*.1f),storyComplete?"Пять столов пройдены. История завершена.":won?"Побед: "+victories:pos.Result());
            float x=Screen.width*.1f, w=Screen.width*.8f;
            if (GUI.Button(new Rect(x,Screen.height*.6f,w,Screen.height*.1f),storyComplete?"В ГЛАВНОЕ МЕНЮ":won?"СЛЕДУЮЩИЙ СОПЕРНИК":"ЕЩЁ ОДНА ПАРТИЯ")) {
                if (storyComplete) {
                    menu=true; victories=0; endless=false;
                }
                pos=Pos.Start(); sel=card=-1; extra=false; busy=false; msg="Ваш ход"; engine="";
                camPos=new Vector3(3.5f,11,-5); camLook=new Vector3(3.5f,0,3);
                for(int i=0;i<cards.Length;i++) cSetActive(i);
                if (!enemy) CreateOpponent();
                Redraw(); Show();
            }
            if (!storyComplete && GUI.Button(new Rect(x,Screen.height*.74f,w,Screen.height*.09f),"В ГЛАВНОЕ МЕНЮ")) { menu=true; victories=0; endless=false; pos=Pos.Start(); sel=card=-1; extra=false; engine=""; if (!enemy) CreateOpponent(); Redraw(); Show(); }
            return;
        }
        if (!grain) {
            grain=new Texture2D(128,256); grain.wrapMode=TextureWrapMode.Repeat;
            for (int x=0;x<128;x++) for (int y=0;y<256;y++) grain.SetPixel(x,y,new Color(0,0,0,(y%3==0?.18f:0)+Random.value*.12f));
            grain.Apply();
        }
        if (Event.current.type==EventType.Repaint)
            GUI.DrawTextureWithTexCoords(new Rect(0,0,Screen.width,Screen.height),grain,new Rect(0,Time.frameCount%3*.37f,Screen.width/256f,Screen.height/512f));
        GUI.Label(new Rect(0,Screen.height*.05f,Screen.width,Screen.height*.2f),(endless?"БЕСКОНЕЧНЫЙ РЕЖИМ":"СЮЖЕТ • ПОСЛЕДНИЙ ХОД")+"\nСОПЕРНИК: "+opponentNames[endless?victories%opponentNames.Length:Mathf.Min(victories,opponentNames.Length-1)]+"\nПОБЕД: "+victories+"\n"+msg+"\n"+engine);
    }
}
