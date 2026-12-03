using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Art Deco world-map artwork and layout; expedition rules stay in ParkProgression.</summary>
    public sealed class ExpeditionMapPresentation : MonoBehaviour
    {
        public ExpeditionMapDefinition Definition { get; private set; }
        public RectTransform Window { get; private set; }
        public RectTransform MapArea { get; private set; }
        public RawImage WorldMap { get; private set; }
        public Action LayoutChanged;
        private RectTransform canvas;
        private readonly List<Sprite> sprites = new List<Sprite>();
        public static ExpeditionMapPresentation Create(Canvas canvas, Action close)
        {
            var root = ManagementWidgets.Modal(canvas,"Expedition world map");
            root.GetComponent<Image>().color = Color.clear; UIThemeElement.Mark(root,UIThemeRole.Ignore);
            var view = root.AddComponent<ExpeditionMapPresentation>(); view.Build(canvas,close); return view;
        }
        private void Build(Canvas owner, Action close)
        {
            Definition = ExpeditionMapDefinition.Current;
            if (Definition == null || Definition.worldMap == null) throw new InvalidOperationException("Expedition map artwork is missing.");
            canvas = (RectTransform)owner.transform;
            ModalGameBackdrop.Attach(gameObject,Definition.blurRadius,Definition.backdropDarkening,Definition.backdropRefreshSeconds);
            Window = ManagementWidgets.Rect(transform,"Expedition map layout",Vector2.zero,Definition.referenceSize);
            Window.anchorMin = Window.anchorMax = Window.pivot = Vector2.one * .5f;
            var frame = Definition.frameRect;
            Panel(Window,"Navy outer exhibition frame",frame,Definition.bluePattern,Definition.blue,8,32);
            Panel(Window,"Burgundy expedition interior",new Rect(frame.x+20,frame.y+20,frame.width-40,frame.height-40),null,Definition.recess,3,22);
            Panel(Window,"Burgundy exhibition header",new Rect(frame.x+22,frame.y+22,frame.width-44,90),Definition.redPattern,Definition.red,0,20);
            Picture(Window,"Expedition crown",new Rect(820,8,280,120),Definition.crest,new Rect(.015625f,0,.96875f,.8359375f));
            Panel(Window,"World map title plaque",Definition.titleRect,Definition.bluePattern,Definition.blue,5,20);
            Label(Window,"Expedition title",Inset(Definition.titleRect,8),"park.progression_presentation.expeditions_world_map",Definition.titleSize,TextAnchor.MiddleCenter);
            Button(Window,"Close expedition map",Definition.closeRect,close,"X");
            var area = Definition.mapRect;
            Panel(Window,"World map gold border",area,null,new Color(.025f,.09f,.105f,1),4,10);
            // Both the full image and its geographic anchors use this same rectangle.
            float inset=Mathf.Clamp(Definition.mapInset,0,Mathf.Min(area.width,area.height)*.5f-1);
            float ratio = (float)Definition.worldMap.width/Definition.worldMap.height;
            float height = Definition.stretchMapToFrame?area.height-inset*2:Mathf.Min(area.height-inset*2,(area.width-inset*2)/ratio);
            float width = Definition.stretchMapToFrame?area.width-inset*2:height*ratio;
            MapArea = ManagementWidgets.Rect(Window,"Map content",area.position+new Vector2((area.width-width)*.5f,(area.height-height)*.5f),new Vector2(width,height));
            MapArea.gameObject.AddComponent<RectMask2D>();
            WorldMap = MapArea.gameObject.AddComponent<RawImage>(); WorldMap.texture=Definition.worldMap;WorldMap.raycastTarget=false;
            UIThemeElement.Mark(MapArea.gameObject,UIThemeRole.Ignore);
            RefreshLayout(); UILayoutElement.Attach(Window).RefreshLayout=RefreshLayout;
        }
        public Text Label(Transform parent,string name,Rect area,string key=null,int size=0,TextAnchor alignment=TextAnchor.UpperLeft)
        {
            var text=ManagementWidgets.Label(parent,name,area.position,area.size,size>0?size:Definition.bodySize);
            text.font=LocalizationFonts.For(Definition.font,text.text);text.color=Definition.text;text.alignment=alignment;
            text.fontStyle=FontStyle.Normal;text.supportRichText=false;text.raycastTarget=false;text.verticalOverflow=VerticalWrapMode.Truncate;
            UIThemeElement.Mark(text.gameObject,UIThemeRole.Ignore);if(key!=null)Loc.Set(text,key);return text;
        }
        public Button Button(Transform parent,string name,Rect area,Action clicked,string caption=null,bool pin=false)
        {
            var button=ManagementWidgets.Button(parent,name,area.position,area.size,()=>clicked?.Invoke(),Definition.bodySize);
            var image=button.GetComponent<Image>(); image.overrideSprite=null;image.sprite=null;image.color=Color.clear;image.canvasRenderer.cullTransparentMesh=false;
            UIThemeElement.Mark(button.gameObject,UIThemeRole.Ignore);UIIcon.Attach(button,UIIconKind.None);button.spriteState=default;
            var label=button.GetComponentInChildren<Text>(true);UIThemeElement.Mark(label.gameObject,UIThemeRole.Ignore);
            label.font=LocalizationFonts.For(Definition.font,label.text);label.fontSize=Definition.bodySize;label.fontStyle=FontStyle.Normal;
            label.alignment=TextAnchor.MiddleCenter;label.color=Definition.text;label.raycastTarget=false;label.supportRichText=false;
            label.resizeTextForBestFit=true;label.resizeTextMaxSize=Definition.bodySize;label.resizeTextMinSize=18;
            label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;
            label.rectTransform.offsetMin=new Vector2(8,3);label.rectTransform.offsetMax=new Vector2(-8,-3);
            if(caption!=null)label.text=caption;
            if(pin)
            {
                var graphic=ManagementWidgets.Rect(button.transform,"Region marker",Vector2.zero,area.size).gameObject.AddComponent<ExpeditionPinGraphic>();
                graphic.color=Definition.recess;graphic.trim=Definition.gold;graphic.raycastTarget=false;graphic.transform.SetAsFirstSibling();
                UIThemeElement.Mark(graphic.gameObject,UIThemeRole.Ignore);
                label.text="";label.gameObject.SetActive(false);
                var symbol=Picture(button.transform,"Expedition destination icon",new Rect(10,7,area.width-20,area.width-20),Definition.markerIcon!=null?Definition.markerIcon:Definition.sendIcon);
                symbol.color=Definition.gold;
                button.targetGraphic=symbol;
            }
            else Panel(button.transform,"Button artwork",new Rect(Vector2.zero,area.size),Definition.redPattern,Definition.red,2,12).SetAsFirstSibling();
            if(!pin)button.targetGraphic=label;button.transition=Selectable.Transition.ColorTint;
            var colors=button.colors;colors.normalColor=pin?Definition.gold:Definition.text;colors.highlightedColor=colors.selectedColor=Color.white;colors.disabledColor=new Color(.42f,.4f,.35f,1);colors.colorMultiplier=1;button.colors=colors;
            return button;
        }
        public void SetSelected(Button button,bool selected,bool permitted=false)
        {
            var marker=button.GetComponentInChildren<ExpeditionPinGraphic>();
            if(marker!=null){marker.color=selected?Definition.selected:permitted?new Color(.12f,.29f,.22f,1):Definition.recess;marker.trim=selected?Color.white:Definition.gold;marker.SetVerticesDirty();}
            var colors=button.colors;
            colors.normalColor=selected?new Color(.12f,.045f,.025f,1):marker!=null?Definition.gold:Definition.text;
            colors.highlightedColor=colors.selectedColor=selected?colors.normalColor:Color.white;
            button.colors=colors;
            if(marker==null)
            {
                var artwork=button.transform.Find("Button artwork");
                if(artwork!=null) foreach(var pattern in artwork.GetComponentsInChildren<RawImage>())
                {
                    pattern.texture=selected?Definition.selectedButtonPattern.texture:Definition.bluePattern.texture;
                    PatternUV(pattern,selected?new Rect(428f/2048,0,1191f/2048,55f/64):new Rect(.08f,.02f,.84f,.60f));
                    pattern.color=selected?Color.white:Definition.blue;
                }
            }
        }
        public void ConnectMarker(Button button,Vector2 destination)
        {
            var rect=(RectTransform)button.transform;
            Vector2 origin=new Vector2(rect.anchoredPosition.x,-rect.anchoredPosition.y);
            Vector2 tip=new Vector2(rect.rect.width*.5f,rect.rect.height),localDestination=destination-origin;
            bool displaced=(localDestination-tip).sqrMagnitude>1;
            var line=button.transform.Find("Geographic connector") as RectTransform;
            var dot=button.transform.Find("Geographic anchor") as RectTransform;
            if(line==null&&!displaced)return;
            if(line==null)
            {
                line=ManagementWidgets.Rect(button.transform,"Geographic connector",Vector2.zero,Vector2.zero);
                var image=line.gameObject.AddComponent<Image>();image.color=Definition.gold;image.raycastTarget=false;
                UIThemeElement.Mark(line.gameObject,UIThemeRole.Ignore);line.SetAsFirstSibling();
                dot=Shape(button.transform,"Geographic anchor",new Rect(0,0,4,4),Definition.gold,2,0).rectTransform;
            }
            line.gameObject.SetActive(displaced);dot.gameObject.SetActive(displaced);
            if(!displaced)return;
            Vector2 direction=new Vector2(localDestination.x-tip.x,tip.y-localDestination.y);
            line.pivot=new Vector2(0,.5f);line.anchoredPosition=new Vector2(tip.x,-tip.y);
            line.sizeDelta=new Vector2(direction.magnitude,1.5f);
            line.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg);
            dot.anchoredPosition=new Vector2(localDestination.x-2,-localDestination.y+2);
        }
        public RectTransform Panel(Transform parent,string name,Rect area,Sprite pattern,Color tint,float stroke=2,float radius=12)
        {
            var root=ManagementWidgets.Rect(parent,name,area.position,area.size);
            Shape(root,"Opaque backing",new Rect(Vector2.zero,area.size),pattern==null?tint:Definition.recess,radius,0);
            if(pattern!=null)
            {
                var mask=Shape(root,"Pattern mask",new Rect(Vector2.one*stroke,area.size-Vector2.one*stroke*2),Color.white,Mathf.Max(0,radius-stroke),0);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
                var size=area.size-Vector2.one*stroke*2;
                var raw=ManagementWidgets.Rect(mask.transform,"Pattern",Vector2.zero,size).gameObject.AddComponent<RawImage>();
                raw.texture=pattern.texture;
                PatternUV(raw,new Rect(.08f,.02f,.84f,.60f));raw.color=tint;raw.raycastTarget=false;UIThemeElement.Mark(raw.gameObject,UIThemeRole.Ignore);
            }
            if(stroke>0)Shape(root,"Gold trim",new Rect(Vector2.zero,area.size),Definition.gold,radius,stroke);
            return root;
        }
        public Image ProgressFill(Transform parent,Rect area)
        {
            var image=Picture(parent,"Expedition progress fill",area,null);
            var sprite=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f);
            sprite.hideFlags=HideFlags.HideAndDontSave;sprites.Add(sprite);image.sprite=sprite;
            image.preserveAspect=false;image.type=Image.Type.Filled;image.fillMethod=Image.FillMethod.Horizontal;
            image.fillOrigin=0;image.color=Definition.progressColor;return image;
        }
        public Image Picture(Transform parent,string name,Rect area,Sprite source,Rect crop=default)
        {
            if(source!=null && crop.width>0)
            {
                var r=source.rect; source=Sprite.Create(source.texture,new Rect(r.x+r.width*crop.x,r.y+r.height*crop.y,r.width*crop.width,r.height*crop.height),Vector2.one*.5f,source.pixelsPerUnit);
                source.hideFlags=HideFlags.HideAndDontSave;sprites.Add(source);
            }
            var image=ManagementWidgets.Rect(parent,name,area.position,area.size).gameObject.AddComponent<Image>();
            image.sprite=source;image.raycastTarget=false;image.preserveAspect=true;UIThemeElement.Mark(image.gameObject,UIThemeRole.Ignore);return image;
        }
        private LoadingScreenRoundedGraphic Shape(Transform parent,string name,Rect area,Color color,float radius,float stroke)
        {
            var graphic=ManagementWidgets.Rect(parent,name,area.position,area.size).gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            graphic.color=color;graphic.radius=radius;graphic.outline=stroke;graphic.raycastTarget=false;UIThemeElement.Mark(graphic.gameObject,UIThemeRole.Ignore);return graphic;
        }
        private static Rect Inset(Rect rect,float margin)=>new Rect(rect.position+Vector2.one*margin,rect.size-Vector2.one*margin*2);
        private static void PatternUV(RawImage image,Rect crop)
        {
            float source=image.texture.width*crop.width/(image.texture.height*crop.height);
            float target=image.rectTransform.rect.width/Mathf.Max(1,image.rectTransform.rect.height);
            float width=crop.width*Mathf.Min(1,target/source),height=crop.height*Mathf.Min(1,source/target);
            image.uvRect=new Rect(crop.x+(crop.width-width)*.5f,crop.y+(crop.height-height)*.5f,width,height);
        }
        public void RefreshLayout()
        {
            if(canvas==null)return;Window.localScale=Vector3.one*Mathf.Max(.1f,Mathf.Min(canvas.rect.width/Definition.referenceSize.x,canvas.rect.height/Definition.referenceSize.y)*Definition.screenFraction);
            LayoutChanged?.Invoke();
        }
        private void LateUpdate()=>RefreshLayout();
        private void OnDestroy(){foreach(var sprite in sprites)if(sprite!=null)Destroy(sprite);}
    }
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ExpeditionPinGraphic : MaskableGraphic
    {
        public Color trim;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();var r=rectTransform.rect;float radius=r.width*.48f;var center=new Vector2(r.center.x,r.yMax-radius-1);
            Disk(mesh,center,radius,trim);Disk(mesh,center,radius-2,color);
            int start=mesh.currentVertCount;
            mesh.AddVert(new Vector3(center.x-8,center.y-radius+5),trim,Vector2.zero);mesh.AddVert(new Vector3(center.x+8,center.y-radius+5),trim,Vector2.zero);mesh.AddVert(new Vector3(center.x,r.yMin),trim,Vector2.zero);mesh.AddTriangle(start,start+1,start+2);
        }
        private static void Disk(VertexHelper mesh,Vector2 center,float radius,Color color)
        {
            int start=mesh.currentVertCount;mesh.AddVert(center,color,Vector2.zero);
            for(int i=0;i<=32;i++){float angle=i*Mathf.PI/16;mesh.AddVert(center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,color,Vector2.zero);if(i>0)mesh.AddTriangle(start,start+i,start+i+1);}
        }
    }
}
