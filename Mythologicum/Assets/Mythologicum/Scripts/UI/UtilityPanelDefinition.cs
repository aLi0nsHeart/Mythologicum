using UnityEngine;
namespace Mythologicum
{
    [CreateAssetMenu(menuName="Mythologicum/UI/Utility panels and confirmations",fileName="ArtDecoUtilityPanels")]
    public sealed class UtilityPanelDefinition : ScriptableObject
    {
        public static UtilityPanelDefinition Current=>Resources.Load<UtilityPanelDefinition>("ArtDecoUtilityPanels");
        public Font font;
        public Sprite pattern,headerPattern,crest;
        public Color background=new Color(.025f,.10f,.11f,1),patternTint=new Color(.4f,.62f,.62f,1);
        public Color gold=new Color(.89f,.73f,.39f,1),text=new Color(1,.94f,.79f,1);
        public float portraitAspect=.7f,landscapeAspect=1.8f,cornerRadius=22,trim=3;
        public float crestTop=-18;
        public Vector4 bodyInsets=new Vector4(24,26,24,96);
        [Tooltip("Width is added to the panel width; a negative width reserves the right margin.")]
        public Rect headerRect=new Rect(18,18,-36,54);
        public Vector2 confirmationSize=new Vector2(820,340);
        public int confirmationFontSize=28;
        [Range(0,1)]public float modalDarkening=.65f;
        private Sprite buttonSprite;
        public Sprite ButtonSprite
        {
            get
            {
                if(buttonSprite!=null)return buttonSprite;
                var options=OptionsMenuDefinition.Current;var source=options.tabMiddle;if(source==null)return null;
                var r=source.rect;var crop=options.tabMiddleCrop;
                buttonSprite=Sprite.Create(source.texture,new Rect(r.x+r.width*crop.x,r.y+r.height*crop.y,r.width*crop.width,r.height*crop.height),Vector2.one*.5f,source.pixelsPerUnit,0,SpriteMeshType.FullRect,new Vector4(24,2,24,2));
                buttonSprite.name="Art Deco utility button";buttonSprite.hideFlags=HideFlags.HideAndDontSave;return buttonSprite;
            }
        }
        private void OnDisable(){if(buttonSprite!=null){if(Application.isPlaying)Destroy(buttonSprite);else DestroyImmediate(buttonSprite);buttonSprite=null;}}
    }
}
