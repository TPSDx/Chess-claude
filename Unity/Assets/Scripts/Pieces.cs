using System.Collections.Generic;
using UnityEngine;
// Фигуры как тела вращения; конь — лофт с эллиптическими сечениями
public static class Pieces {
    static readonly float[][] P={null,
        new[]{.42f,.12f,.46f,.2f,.5f,.12f,.56f,.16f,.66f,.17f,.75f,.11f,.78f,0},
        null,
        new[]{.7f,.11f,.74f,.19f,.78f,.12f,.9f,.18f,1.02f,.13f,1.12f,.04f,1.15f,.07f,1.2f,0},
        new[]{.24f,.22f,.6f,.19f,.66f,.27f,.84f,.27f,.84f,.19f,.76f,.19f,.76f,0},
        new[]{.85f,.11f,.9f,.22f,.94f,.14f,1.14f,.23f,1.14f,.17f,1.18f,.08f,1.25f,.09f,1.3f,0},
        new[]{.95f,.12f,1f,.23f,1.04f,.15f,1.24f,.2f,1.3f,.08f,1.32f,0}};
    static Vector4 V(float y,float r)=>new Vector4(y,r,r,0); // y, радиус X, радиус Z, сдвиг Z
    public static Mesh Make(int k) {
        var g=new List<Vector4>{V(0,0),V(0,.36f),V(.08f,.36f),V(.12f,.28f),V(.18f,.26f)};
        if (k==2) g.AddRange(new Vector4[]{new(.3f,.17f,.2f,-.02f),new(.5f,.12f,.17f,-.04f),new(.65f,.13f,.17f,.02f),new(.72f,.11f,.28f,.11f),
            new(.82f,.12f,.27f,.08f),new(.93f,.1f,.15f,-.02f),new(1f,.07f,.08f,-.05f),new(1.1f,0,0,-.08f)});
        else for (int i=0;i<P[k].Length;i+=2) g.Add(V(P[k][i],P[k][i+1]));
        const int N=16; var v=new List<Vector3>(); var t=new List<int>();
        for (int i=1;i<g.Count;i++) {
            int s=v.Count;
            for (int j=0;j<=N;j++) for (int e=i-1;e<=i;e++) {
                float a=j*Mathf.PI*2/N; var q=g[e];
                v.Add(new Vector3(Mathf.Cos(a)*q.y,q.x,Mathf.Sin(a)*q.z+q.w));
            }
            for (int j=0;j<N;j++) { int b=s+j*2; t.AddRange(new[]{b,b+1,b+2,b+2,b+1,b+3}); }
        }
        var m=new Mesh(); m.SetVertices(v); m.SetTriangles(t,0); m.RecalculateNormals(); return m;
    }
}