using System;
using System.Collections;
using UnityEngine;
// UCI-клиент; бинарник лежит в APK как libstockfish.so
public class Stockfish {
    AndroidJavaObject proc, reader, writer;
    public string Error="";
    public Stockfish() {
        if (Application.platform!=RuntimePlatform.Android) { Error="только на Android"; return; }
        try {
            var dir=new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity")
                .Call<AndroidJavaObject>("getApplicationInfo").Get<string>("nativeLibraryDir");
            proc=new AndroidJavaClass("java.lang.Runtime").CallStatic<AndroidJavaObject>("getRuntime")
                .Call<AndroidJavaObject>("exec",dir+"/libstockfish.so");
            reader=new AndroidJavaObject("java.io.BufferedReader",new AndroidJavaObject("java.io.InputStreamReader",proc.Call<AndroidJavaObject>("getInputStream")));
            writer=new AndroidJavaObject("java.io.PrintWriter",proc.Call<AndroidJavaObject>("getOutputStream"),true);
            Send("uci"); Send("setoption name Skill Level value 5"); Send("isready");
        } catch (Exception e) { Error=e.Message; proc=null; }
    }
    void Send(string s)=>writer.Call("println",s);
    static string Name(int q)=>$"{(char)('a'+q%8)}{q/8+1}";
    public static string Fen(Pos p) {
        var s=""; var B=p.B;
        for (int r=7;r>=0;r--) {
            int e=0;
            for (int f=0;f<8;f++) { int v=B[r*8+f]; if (v==0) { e++; continue; } if (e>0) { s+=e; e=0; } s+=v>0?"PNBRQK"[v-1]:"pnbrqk"[-v-1]; }
            if (e>0) s+=e; if (r>0) s+="/";
        }
        var c="";
        if ((p.Castle&1)!=0&&B[4]==6&&B[7]==4) c+="K";
        if ((p.Castle&2)!=0&&B[4]==6&&B[0]==4) c+="Q";
        if ((p.Castle&4)!=0&&B[60]==-6&&B[63]==-4) c+="k";
        if ((p.Castle&8)!=0&&B[60]==-6&&B[56]==-4) c+="q";
        return $"{s} {(p.White?"w":"b")} {(c==""?"-":c)} {(p.Ep<0?"-":Name(p.Ep))} {p.Half} 1";
    }
    public IEnumerator Think(Pos pos, Action<Move> done) {
        if (proc==null) yield break;
        string best=null;
        try { Send("position fen "+Fen(pos)); Send("go movetime 600"); } catch (Exception e) { Error=e.Message; yield break; }
        for (float end=Time.realtimeSinceStartup+8; best==null && Time.realtimeSinceStartup<end;) {
            try { while (best==null && reader.Call<bool>("ready")) { var s=reader.Call<string>("readLine"); if (s.StartsWith("bestmove")) best=s.Split(' ')[1]; } }
            catch (Exception e) { Error=e.Message; yield break; }
            yield return null;
        }
        if (best==null) { Error="нет ответа"; proc.Call("destroy"); proc=null; yield break; }
        foreach (var m in pos.Legal())
            if (best.StartsWith(Name(m.From)+Name(m.To)) && (m.Promo==0 || best.EndsWith("  nbrq"[m.Promo].ToString()))) { done(m); yield break; }
    }
}