using System;
using System.Collections.Generic;

public struct Move { public int From, To, Promo; public Move(int f,int t,int p=0){From=f;To=t;Promo=p;} }

// 1 пешка, 2 конь, 3 слон, 4 ладья, 5 ферзь, 6 король; плюс — белые, минус — чёрные
public class Pos {
    public int[] B = new int[64];
    public bool White = true;
    public int Castle = 15, Ep = -1, Half;

    static readonly int[,] Knight = {{1,2},{2,1},{2,-1},{1,-2},{-1,-2},{-2,-1},{-2,1},{-1,2}};
    static readonly int[,] Dir = {{1,0},{-1,0},{0,1},{0,-1},{1,1},{1,-1},{-1,1},{-1,-1}};
    static readonly int[] Val = {0,100,320,330,500,900,0};

    public static Pos Start() {
        var p = new Pos(); int[] back = {4,2,3,5,6,3,2,4};
        for (int f=0; f<8; f++) { p.B[f]=back[f]; p.B[8+f]=1; p.B[48+f]=-1; p.B[56+f]=-back[f]; }
        return p;
    }
    public Pos Clone() { var p=(Pos)MemberwiseClone(); p.B=(int[])B.Clone(); return p; }
    public void RemovePieceAt(int square) {
        if (square==7) Castle &= ~1;
        else if (square==0) Castle &= ~2;
        else if (square==63) Castle &= ~4;
        else if (square==56) Castle &= ~8;
        B[square]=0; Ep=-1; Half=0;
    }
    static int Sq(int f,int r) => f<0||f>7||r<0||r>7 ? -1 : r*8+f;

    public bool Attacked(int sq, bool byWhite) {
        int f=sq%8, r=sq/8, s=byWhite?1:-1;
        for (int df=-1; df<=1; df+=2) { int t=Sq(f+df,r-s); if (t>=0 && B[t]==s) return true; }
        for (int i=0;i<8;i++) {
            int n=Sq(f+Knight[i,0], r+Knight[i,1]); if (n>=0 && B[n]==2*s) return true;
            for (int d=1; d<8; d++) {
                int t=Sq(f+Dir[i,0]*d, r+Dir[i,1]*d); if (t<0) break;
                if (B[t]==0) continue;
                int k=B[t]*s;
                if (k==5 || (k==6&&d==1) || k==(i<4?4:3)) return true;
                break;
            }
        }
        return false;
    }
    public bool InCheck(bool white) => Attacked(Array.IndexOf(B, white?6:-6), !white);

    public List<Move> Legal() {
        var l=new List<Move>(); int s=White?1:-1;
        for (int sq=0; sq<64; sq++) {
            int k=B[sq]*s; if (k<=0) continue;
            int f=sq%8, r=sq/8;
            if (k==1) {
                int one=Sq(f,r+s);
                if (one>=0 && B[one]==0) { Add(l,sq,one); if (r==(White?1:6) && B[one+8*s]==0) Add(l,sq,one+8*s); }
                for (int df=-1; df<=1; df+=2) { int t=Sq(f+df,r+s); if (t>=0 && (B[t]*s<0 || t==Ep)) Add(l,sq,t); }
            } else if (k==2) {
                for (int i=0;i<8;i++) { int t=Sq(f+Knight[i,0],r+Knight[i,1]); if (t>=0 && B[t]*s<=0) Add(l,sq,t); }
            } else {
                for (int i=(k==3?4:0); i<(k==4?4:8); i++)
                    for (int d=1; d<=(k==6?1:7); d++) {
                        int t=Sq(f+Dir[i,0]*d,r+Dir[i,1]*d); if (t<0 || B[t]*s>0) break;
                        Add(l,sq,t); if (B[t]!=0) break;
                    }
            }
        }
        // рокировка
        int h=White?0:56, K=h+4; bool e=!White;
        if (B[K]==6*s && !Attacked(K,e)) {
            if ((Castle&(White?1:4))!=0 && B[h+7]==4*s && B[h+5]==0 && B[h+6]==0 && !Attacked(h+5,e) && !Attacked(h+6,e)) l.Add(new Move(K,h+6));
            if ((Castle&(White?2:8))!=0 && B[h]==4*s && B[h+1]==0 && B[h+2]==0 && B[h+3]==0 && !Attacked(h+3,e) && !Attacked(h+2,e)) l.Add(new Move(K,h+2));
        }
        return l;
    }
    void Add(List<Move> l,int from,int to) {
        if (Math.Abs(B[to])==6) return; // Короля нельзя снимать с доски.
        bool promo = Math.Abs(B[from])==1 && (to<8 || to>55);
        for (int p=promo?5:0; p>=(promo?2:0); p--) {
            var m=new Move(from,to,p);
            if (!Make(m).InCheck(White)) l.Add(m);
        }
    }
    static int Rights(int q) => q==4?12 : q==60?3 : q==7?14 : q==0?13 : q==63?11 : q==56?7 : 15;

    public Pos Make(Move m) {
        var p=Clone(); int pc=B[m.From], k=Math.Abs(pc), s=Math.Sign(pc);
        p.Half = k==1||B[m.To]!=0 ? 0 : Half+1;
        if (k==1 && m.To==Ep) p.B[m.To-8*s]=0;
        p.B[m.To] = m.Promo>0 ? m.Promo*s : pc; p.B[m.From]=0;
        if (k==6 && Math.Abs(m.To-m.From)==2) {
            int rf = m.To>m.From ? m.From+3 : m.From-4, rt=(m.From+m.To)/2;
            p.B[rt]=p.B[rf]; p.B[rf]=0;
        }
        p.Ep = k==1 && Math.Abs(m.To-m.From)==16 ? (m.From+m.To)/2 : -1;
        p.Castle &= Rights(m.From) & Rights(m.To);
        p.White=!White;
        return p;
    }
    public string Result() {
        if (Legal().Count==0) return InCheck(White) ? (White?"Мат. Поражение":"Мат. Победа!") : "Пат";
        return Half>=100 ? "Ничья: 50 ходов" : null;
    }
    int Eval() {
        int e=0;
        for (int i=0;i<64;i++) {
            int k=Math.Abs(B[i]); if (k==0) continue;
            e += Math.Sign(B[i]) * (Val[k] + (k<6 ? 14-Math.Abs(2*(i%8)-7)-Math.Abs(2*(i/8)-7) : 0));
        }
        return White?e:-e;
    }
    int Search(int d,int a,int b) {
        if (d==0) return Eval();
        var l=Legal(); if (l.Count==0) return InCheck(White) ? -100000-d : 0;
        l.Sort((x,y)=>Math.Abs(B[y.To]).CompareTo(Math.Abs(B[x.To])));
        foreach (var m in l) { int v=-Make(m).Search(d-1,-b,-a); if (v>=b) return v; if (v>a) a=v; }
        return a;
    }
    public Move Best(int depth) {
        var l=Legal(); var best=l[0]; int a=-1000000;
        foreach (var m in l) { int v=-Make(m).Search(depth-1,-1000000,-a); if (v>a) { a=v; best=m; } }
        return best;
    }

    public string Fen() {
        var ranks=new List<string>();
        const string names=" pnbrqk";
        for(int r=7;r>=0;r--) {
            int empty=0; var row="";
            for(int f=0;f<8;f++) {
                int piece=B[r*8+f];
                if(piece==0) { empty++; continue; }
                if(empty>0) { row+=empty.ToString(); empty=0; }
                char ch=names[Math.Abs(piece)];
                row+=piece>0?char.ToUpperInvariant(ch):ch;
            }
            if(empty>0) row+=empty.ToString();
            ranks.Add(row);
        }
        string castling="";
        if((Castle&1)!=0) castling+="K";
        if((Castle&2)!=0) castling+="Q";
        if((Castle&4)!=0) castling+="k";
        if((Castle&8)!=0) castling+="q";
        if(castling.Length==0) castling="-";
        string ep=Ep<0?"-":((char)('a'+Ep%8)).ToString()+((char)('1'+Ep/8)).ToString();
        return string.Join("/",ranks)+" "+(White?"w":"b")+" "+castling+" "+ep+" "+Half+" 1";
    }

    public long Perft(int d) { if (d==0) return 1; long n=0; foreach (var m in Legal()) n+=Make(m).Perft(d-1); return n; }
}