using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
public class ConstellationRenderer : MonoBehaviour
{
    public Color lineColor=new Color(.35f,.88f,1f,.9f);
    public Vector2 geometryScale=Vector2.one;
    readonly List<RectTransform> nodes=new List<RectTransform>(), lines=new List<RectTransform>();
    public void Build(Vector2[] positions,int[][] edges,Sprite star)
    {
        Clear();
        for(int i=0;i<edges.Length;i++){var g=new GameObject("Edge "+i,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));g.transform.SetParent(transform,false);var im=g.GetComponent<Image>();im.color=lineColor;im.raycastTarget=false;lines.Add(g.GetComponent<RectTransform>());}
        for(int i=0;i<positions.Length;i++){var g=new GameObject("Star "+i,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));g.transform.SetParent(transform,false);var im=g.GetComponent<Image>();im.sprite=star;im.color=new Color(1f,.82f,.42f,1f);im.preserveAspect=true;im.raycastTarget=false;nodes.Add(g.GetComponent<RectTransform>());}
        UpdateGeometry(positions,edges);
    }
    public void UpdateGeometry(Vector2[] positions,int[][] edges)
    {
        float size=GetComponent<RectTransform>().rect.width;if(size<=0)size=180;
        for(int i=0;i<positions.Length&&i<nodes.Count;i++){nodes[i].anchoredPosition=Vector2.Scale(positions[i],geometryScale)*size;nodes[i].sizeDelta=Vector2.one*Mathf.Clamp(size*.075f,7,15);}
        for(int i=0;i<edges.Length&&i<lines.Count;i++){Vector2 a=Vector2.Scale(positions[edges[i][0]],geometryScale)*size,b=Vector2.Scale(positions[edges[i][1]],geometryScale)*size,d=b-a;lines[i].anchoredPosition=(a+b)*.5f;lines[i].sizeDelta=new Vector2(d.magnitude,Mathf.Clamp(size*.012f,1.5f,3));lines[i].localEulerAngles=new Vector3(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);}
    }
    public void SetTint(Color c){foreach(var n in nodes)n.GetComponent<Image>().color=c;foreach(var l in lines)l.GetComponent<Image>().color=c;}
    void Update(){float t=Time.unscaledTime*1.6f;for(int i=0;i<nodes.Count;i++){float pulse=1f+Mathf.Sin(t+i*.71f)*.035f;nodes[i].localScale=Vector3.one*pulse;}}
    public void Clear(){nodes.Clear();lines.Clear();for(int i=transform.childCount-1;i>=0;i--)Destroy(transform.GetChild(i).gameObject);}
}

