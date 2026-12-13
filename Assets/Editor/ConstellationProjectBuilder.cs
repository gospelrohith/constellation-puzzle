using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.IO;

public static class ConstellationProjectBuilder
{
    const string Art="Assets/Art/";
    static Font font;
    [MenuItem("Constellation/Build Puzzle Scene")]
    public static void Build()
    {
        EnsureSprites();
        var easy=MakePuzzle("Puzzle_01","The Celestial Crown","Easy",1);
        var med=MakePuzzle("Puzzle_02","The Wandering Serpent","Medium",4);
        var hard=MakePuzzle("Puzzle_03","The Broken Meridian","Hard",7);
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvasGo=new GameObject("Puzzle Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=canvasGo.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        var scaler=canvasGo.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1920,1080); scaler.matchWidthOrHeight=.5f;
        if(Object.FindAnyObjectByType<EventSystem>()==null)new GameObject("Event System",typeof(EventSystem),typeof(StandaloneInputModule));
        Image bg=ImageBox(canvasGo.transform,"Console Background",new Vector2(0,0),new Vector2(1920,1080),"Ornate Steampunk Astronomical Control Panel.png",true);
        bg.type=Image.Type.Simple;
        Text title=Label(canvasGo.transform,"Title","THE CELESTIAL OBSERVATORY",32,new Vector2(0,504),new Vector2(800,52),new Color(1f,.82f,.49f),TextAnchor.MiddleCenter);
        title.fontStyle=FontStyle.Bold; 

        Image plaque=ImageBox(canvasGo.transform,"Date Control Plaque",new Vector2(-515,405),new Vector2(750,242),"Ornate Steampunk Glass UI Plaque.png");
        Label(canvasGo.transform,"Month Label","MONTH",14,new Vector2(-820,426),new Vector2(100,24),new Color(.86f,.76f,.58f));
        Label(canvasGo.transform,"Day Label","DAY",14,new Vector2(-650,426),new Vector2(75,24),new Color(.86f,.76f,.58f));
        Label(canvasGo.transform,"Time Label","TIME",14,new Vector2(-480,426),new Vector2(110,24),new Color(.86f,.76f,.58f));
        InputField month=Input(canvasGo.transform,"Month Input",new Vector2(-820,387),new Vector2(115,38),"MM");
        InputField day=Input(canvasGo.transform,"Day Input",new Vector2(-650,387),new Vector2(115,38),"DD");
        InputField time=Input(canvasGo.transform,"Time Input",new Vector2(-480,387),new Vector2(145,38),"HH:MM");
        Button align=ButtonBox(canvasGo.transform,"Align Coordinates","CALIBRATE",new Vector2(-265,392),new Vector2(210,54));

        Image parchment=ImageBox(canvasGo.transform,"Parchment Clue",new Vector2(-515,180),new Vector2(620,258),"Antique Torn Parchment Scroll Cutout.png");
        Text clue=Label(canvasGo.transform,"Clue Text","The celestial gate awakens at 21:30\non the eighth night of October.",21,new Vector2(-515,180),new Vector2(540,105),new Color(.24f,.17f,.1f),TextAnchor.MiddleCenter);
        clue.fontStyle=FontStyle.Italic;

        Image map=ImageBox(canvasGo.transform,"Astronomical Target Map",new Vector2(455,292),new Vector2(900,370),"Antique Brass Cosmic Star Map HUD.png");
        Text mapTitle=Label(canvasGo.transform,"Map Title","TARGET CONSTELLATION  /  THE CELESTIAL CROWN",16,new Vector2(455,435),new Vector2(720,30),new Color(1f,.82f,.47f),TextAnchor.MiddleCenter); mapTitle.fontStyle=FontStyle.Bold;
        var mapRoot=Rect(canvasGo.transform,"Target Map Contents",new Vector2(455,285),new Vector2(760,270));
        var graphRoot=Rect(mapRoot,"Target Graph",Vector2.zero,new Vector2(760,270));
        var mapRenderer=graphRoot.gameObject.AddComponent<ConstellationRenderer>();
        var target=mapRoot.gameObject.AddComponent<TargetConstellationRenderer>(); target.constellationRenderer=mapRenderer;
        Image veil=ImageBox(mapRoot,"Map Inactive Veil",Vector2.zero,new Vector2(760,270),null);veil.color=new Color(.02f,.025f,.04f,.9f);veil.raycastTarget=false;target.inactiveVeil=veil;
        Text instructions=Label(canvasGo.transform,"Map Hint","ENTER THE CLUE TO REVEAL THE STAR CHART",13,new Vector2(455,72),new Vector2(700,28),new Color(.69f,.75f,.77f),TextAnchor.MiddleCenter);

        var dialPrefab=CreateDialPrefab();
        var dials=new ConstellationDial[12];
        string[] numerals={"I","II","III","IV","V","VI","VII","VIII","IX","X","XI","XII"};
        for(int i=0;i<12;i++)
        {
            int row=i/6,col=i%6; float x=-750+col*300; float y=row==0?-115:-380;
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(dialPrefab,canvas.transform);instance.name="Constellation Dial "+numerals[i];
            var rt=instance.GetComponent<RectTransform>(); SetRect(rt,new Vector2(x,y),new Vector2(182,182));
            dials[i]=instance.GetComponent<ConstellationDial>();
            Label(instance.transform,"Dial Index",numerals[i],12,new Vector2(0,-74),new Vector2(58,18),new Color(.95f,.78f,.43f),TextAnchor.MiddleCenter);
        }
        var reset=ButtonBox(canvasGo.transform,"Reset Button","RESET CHAMBER",new Vector2(835,-505),new Vector2(190,48));
        Text status=Label(canvasGo.transform,"Puzzle Status","ENTER THE CELESTIAL DATE",20,new Vector2(450,30),new Vector2(560,34),new Color(.82f,.72f,.51f),TextAnchor.MiddleCenter);status.fontStyle=FontStyle.Bold;
        Text progress=Label(canvasGo.transform,"Puzzle Progress","ALIGNMENT  0%",16,new Vector2(450,-5),new Vector2(360,26),new Color(.68f,.86f,.91f),TextAnchor.MiddleCenter);
        var victory=ImageBox(canvasGo.transform,"Success Alignment VFX",new Vector2(455,275),new Vector2(350,350),"Arcane Golden Cyan Portal Ring.png");victory.gameObject.SetActive(false);victory.raycastTarget=false;
        var success=Rect(canvasGo.transform,"Success Panel",new Vector2(455,280),new Vector2(630,135));
        var sBg=success.gameObject.AddComponent<Image>();sBg.color=new Color(.025f,.045f,.065f,.92f);
        var sText=Label(success,"Success Text","CONSTELLATION ALIGNED",29,Vector2.zero,new Vector2(610,100),new Color(1f,.84f,.48f),TextAnchor.MiddleCenter);sText.fontStyle=FontStyle.Bold;success.gameObject.SetActive(false);

        var managerGo=new GameObject("Puzzle Manager");var manager=managerGo.AddComponent<PuzzleManager>();
        manager.puzzle=easy;manager.dials=dials;manager.targetMap=target;manager.starSprite=LoadSprite("Golden Starburst Light Flare.png");manager.successVfx=victory;manager.successPanel=success.gameObject;manager.statusText=status;manager.progressText=progress;manager.clueText=clue;manager.monthInput=month;manager.dayInput=day;manager.timeInput=time;manager.alignButton=align;manager.resetButton=reset;
        EditorSceneManager.SaveScene(scene,"Assets/Scenes/ConstellationPuzzle.unity");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Scenes/ConstellationPuzzle.unity",true)};
        AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        Debug.Log("Constellation puzzle scene built. Dial count: "+dials.Length);
    }

    public static void BuildAndRunQA()
    {
        Build();
        ConstellationPuzzleQA.Run();
    }

    static PuzzleDefinition MakePuzzle(string id,string name,string diff,int seed)
    {
        string path="Assets/Data/"+id+".asset";var found=AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(path);if(found!=null)AssetDatabase.DeleteAsset(path);
        var p=PuzzleMapGenerator.Create(id,name,diff,seed,10,8,"21:30");AssetDatabase.CreateAsset(p,path);return p;
    }
    static void EnsureSprites()
    {
        var files=Directory.GetFiles(Art,"*.png");foreach(var file in files)
        {
            string path=file.Replace('\\','/');var ti=AssetImporter.GetAtPath(path) as TextureImporter;
            if(ti!=null&&(ti.textureType!=TextureImporterType.Sprite||ti.spriteImportMode!=SpriteImportMode.Single)){ti.textureType=TextureImporterType.Sprite;ti.spriteImportMode=SpriteImportMode.Single;ti.alphaIsTransparency=true;ti.SaveAndReimport();}
        }
    }
    static Sprite LoadSprite(string name)=>AssetDatabase.LoadAssetAtPath<Sprite>(Art+name);
    static GameObject CreateDialPrefab()
    {
        const string path="Assets/Prefabs/ConstellationDial.prefab";
        var root=new GameObject("ConstellationDial",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button),typeof(ConstellationDial));
        SetRect(root.GetComponent<RectTransform>(),Vector2.zero,new Vector2(180,180));
        var frame=root.GetComponent<Image>();frame.sprite=LoadSprite("Ornate Steampunk Bronze Porthole Frame.png");frame.preserveAspect=true;frame.raycastTarget=true;
        var glass=ImageBox(root.transform,"Glass",Vector2.zero,new Vector2(139,139),"Glossy Dark Nebula Glass Orb.png");glass.raycastTarget=false;
        var glow=ImageBox(root.transform,"SelectionGlow",Vector2.zero,new Vector2(132,132),"Arcane Golden Cyan Portal Ring.png");glow.color=new Color(.1f,.5f,.65f,.15f);glow.raycastTarget=false;
        var graph=Rect(root.transform,"ConstellationRoot",Vector2.zero,new Vector2(118,118));
        var renderer=graph.gameObject.AddComponent<ConstellationRenderer>();
        var comp=root.GetComponent<ConstellationDial>();comp.constellationRenderer=renderer;comp.selectionGlow=glow;comp.frame=frame;
        var btn=root.GetComponent<Button>();btn.transition=Selectable.Transition.None;
        PrefabUtility.SaveAsPrefabAsset(root,path);Object.DestroyImmediate(root);return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }
    static InputField Input(Transform parent,string name,Vector2 center,Vector2 size,string hint)
    {
        var root=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(InputField));root.transform.SetParent(parent,false);SetRect(root.GetComponent<RectTransform>(),center,size);
        var bg=root.GetComponent<Image>();bg.color=new Color(.055f,.065f,.072f,.95f);bg.raycastTarget=true;
        var text=Label(root.transform,"Text","",18,Vector2.zero,size,new Color(1f,.89f,.68f),TextAnchor.MiddleCenter);text.supportRichText=false;
        var ph=Label(root.transform,"Placeholder",hint,17,Vector2.zero,size,new Color(.53f,.5f,.43f),TextAnchor.MiddleCenter);ph.fontStyle=FontStyle.Italic;
        var field=root.GetComponent<InputField>();field.textComponent=text;field.placeholder=ph;field.characterLimit=5;field.contentType=InputField.ContentType.Standard;return field;
    }
    static Button ButtonBox(Transform parent,string name,string caption,Vector2 center,Vector2 size)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));go.transform.SetParent(parent,false);SetRect(go.GetComponent<RectTransform>(),center,size);
        var im=go.GetComponent<Image>();im.color=new Color(.31f,.22f,.11f,.96f);im.raycastTarget=true;
        var btn=go.GetComponent<Button>();btn.transition=Selectable.Transition.ColorTint;btn.targetGraphic=im;
        var colors=btn.colors;colors.normalColor=new Color(.76f,.58f,.29f);colors.highlightedColor=new Color(1f,.82f,.43f);colors.pressedColor=new Color(.38f,.8f,.83f);btn.colors=colors;
        var label=Label(go.transform,"Label",caption,16,Vector2.zero,size,new Color(1f,.86f,.56f),TextAnchor.MiddleCenter);label.fontStyle=FontStyle.Bold;return btn;
    }
    static Image ImageBox(Transform parent,string name,Vector2 center,Vector2 size,string spriteName,bool stretch=false)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));go.transform.SetParent(parent,false);SetRect(go.GetComponent<RectTransform>(),center,size);
        var image=go.GetComponent<Image>();if(spriteName!=null){image.sprite=LoadSprite(spriteName);image.preserveAspect=!stretch;}image.raycastTarget=false;return image;
    }
    static RectTransform Rect(Transform parent,string name,Vector2 center,Vector2 size)
    {
        var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);SetRect(go.GetComponent<RectTransform>(),center,size);return go.GetComponent<RectTransform>();
    }
    static Text Label(Transform parent,string name,string value,int size,Vector2 center,Vector2 rectSize,Color color,TextAnchor anchor=TextAnchor.MiddleCenter)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Text));go.transform.SetParent(parent,false);SetRect(go.GetComponent<RectTransform>(),center,rectSize);
        var t=go.GetComponent<Text>();t.font=font;t.text=value;t.fontSize=size;t.color=color;t.alignment=anchor;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Overflow;t.raycastTarget=false;return t;
    }
    static void SetRect(RectTransform rt,Vector2 center,Vector2 size){rt.anchorMin=rt.anchorMax=new Vector2(.5f,.5f);rt.pivot=new Vector2(.5f,.5f);rt.anchoredPosition=center;rt.sizeDelta=size;rt.localScale=Vector3.one;}
}

