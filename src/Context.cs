using System;
using System.Collections.Generic;
using System.Linq;

namespace CspRussian {
// Exact UTF-8 digests only. Never search across resource files or group boundaries.
internal static class Context {
    sealed class Votes {
        readonly Dictionary<ulong,string> map=new Dictionary<ulong,string>();
        internal void Add(ulong k,string value){
            string old;
            if(map.TryGetValue(k,out old)&&old!=value)value=null;
            map[k]=value; // A disagreement or a protected field vetoes this translation.
        }
        internal bool Get(ulong k,out string value){return map.TryGetValue(k,out value);}
    }
    sealed class Span {
        public Field[] Rows;
        public int Start,Length;
        public Span(Field[] a,int i,int n){Rows=a;Start=i;Length=n;}
    }
    static void Index(Dictionary<string,Span> map,string key,Span item){
        if(map.ContainsKey(key))map[key]=null;
        else map.Add(key,item);
    }
    // A group can change its ID. A run of adjacent phrases can also move inside
    // a group. Require a single occurrence on both sides before transferring it.
    static Dictionary<string,Span> Blocks(Entry f) {
        var index=new Dictionary<string,Span>();
        var groups=f.Corpus.GroupBy(x=>x.Key>>32).Select(x=>x.ToArray()).ToArray();
        var ids=groups.Select(g=>Util.Sha(Util.Utf.GetBytes(string.Concat(g.Select(x=>x.Hash))))).ToArray();
        for(int pos=0;pos<groups.Length;pos++){
            var a=groups[pos];
            // Tiny dialogs often contain only OK / Cancel. Compare their complete
            // sequence and the dialogs on either side. Never cross a module.
            if(a.Length<3){
                Index(index,"D"+(a[0].Key>>32)+"_"+ids[pos]+"_"+string.Join(",",a.Select(x=>(uint)x.Key)),new Span(a,0,a.Length));
            }
            for(int radius=1;radius<=3;radius++){
                int start=Math.Max(0,pos-radius),end=Math.Min(groups.Length,pos+radius+1);
                if(end-start<3||ids.Skip(start).Take(end-start).Distinct().Take(3).Count()<3)continue;
                string neighborhood="N"+(pos-start)+"_"+string.Concat(ids.Skip(start).Take(end-start));
                Index(index,neighborhood,new Span(a,0,a.Length));
            }
            if(a.Length<3)continue;
            if(a.Select(x=>x.Hash).Distinct().Take(3).Count()==3)
                Index(index,"G"+Util.Sha(Util.Utf.GetBytes(string.Concat(a.Select(x=>x.Hash)))),new Span(a,0,a.Length));
            for(int i=0;i+2<a.Length;i++){
                string l=a[i].Hash,m=a[i+1].Hash,r=a[i+2].Hash;
                if(l==m&&m==r)continue;
                Index(index,l+m+r,new Span(a,i,3));
            }
        }
        return index;
    }
    // Handle insertions around an isolated field. Accept only if every old
    // field still occurs in order in one group, pinned by independent labels.
    static void Insertions(Entry spec,Entry file,Votes votes){
        var targets=file.Corpus.GroupBy(r=>r.Key>>32).ToDictionary(g=>g.Key,g=>g.ToArray());
        var unique=file.Corpus.GroupBy(r=>r.Hash).Where(g=>g.Count()==1)
            .ToDictionary(g=>g.Key,g=>g.First().Key>>32);
        var pins=new HashSet<string>(spec.Corpus.GroupBy(r=>r.Hash).Where(g=>g.Count()==1).Select(g=>g.Key));
        foreach(var group in spec.Corpus.GroupBy(r=>r.Key>>32)){
            var a=group.ToArray();
            if(a.Length<4)continue;
            var anchors=a.Where(x=>pins.Contains(x.Hash)&&unique.ContainsKey(x.Hash)).Select(x=>unique[x.Hash]).ToList();
            if(anchors.Count<3)continue;
            var winner=anchors.GroupBy(x=>x).OrderByDescending(x=>x.Count()).First();
            if(winner.Count()<3||winner.Count()*10<anchors.Count*9)continue;
            var b=targets[winner.Key];
            BridgeGaps(spec,a,b,votes);
            if(winner.Count()!=anchors.Count)continue;
            if(b.Length<=a.Length||b.Length>a.Length*2)continue;
            int[] positions=new int[a.Length];
            int i=0;
            for(int j=0;j<b.Length&&i<a.Length;j++)
                if(a[i].Hash==b[j].Hash)positions[i++]=j;
            if(i!=a.Length)continue;
            i--;
            for(int j=b.Length-1;j>=0&&i>=0;j--){
                if(a[i].Hash!=b[j].Hash)continue;
                if(positions[i]==j){
                    string value;spec.Changes.TryGetValue(a[i].Key,out value);
                    votes.Add(b[j].Key,value);
                }
                i--;
            }
        }
    }
    // In a strongly identified group use unique labels as ordered anchors.
    // Repeated labels may move only inside an identical interval bounded by
    // two independent anchors. An edit in that interval invalidates the run.
    static void BridgeGaps(Entry spec,Field[] a,Field[] b,Votes votes){
        var left=Enumerable.Range(0,a.Length).GroupBy(i=>a[i].Hash).Where(g=>g.Count()==1)
            .ToDictionary(g=>g.Key,g=>g.First());
        var right=Enumerable.Range(0,b.Length).GroupBy(i=>b[i].Hash).Where(g=>g.Count()==1)
            .ToDictionary(g=>g.Key,g=>g.First());
        var order=left.Keys.Where(k=>right.ContainsKey(k)).OrderBy(k=>left[k]).ToArray();
        if(order.Length<3||order.Length*2<Math.Max(left.Count,right.Count))return;
        int previous=-1,other=-1;
        for(int i=0;i<order.Length;i++){
            int u=left[order[i]],v=right[order[i]];
            if(i>0&&i+1<order.Length&&other<v&&v<right[order[i+1]]){
                string text;spec.Changes.TryGetValue(a[u].Key,out text);
                votes.Add(b[v].Key,text);
            }
            if(previous>=0&&u-previous==v-other&&u>previous+1){
                bool same=true;
                for(int j=1;j<u-previous;j++)if(a[previous+j].Hash!=b[other+j].Hash){same=false;break;}
                if(same)for(int j=1;j<u-previous;j++){
                    string label;spec.Changes.TryGetValue(a[previous+j].Key,out label);
                    votes.Add(b[other+j].Key,label);
                }
            }
            previous=u;other=v;
        }
    }
    // A build may renumber an entire file. When the complete sequence and
    // every group boundary match, position has the same verified context.
    static bool SameStructure(List<Field> a,List<Field> b){
        if(a.Count!=b.Count||a.Count<3)return false;
        for(int i=0;i<a.Count;i++){
            if(a[i].Hash!=b[i].Hash)return false;
            if(i==0)continue;
            if(((a[i].Key>>32)==(a[i-1].Key>>32))!=((b[i].Key>>32)==(b[i-1].Key>>32)))return false;
        }
        return true;
    }
    internal static void Select(Entry[] refs,Entry file){
        var input=Blocks(file);
        var entire=new Votes();var dialogs=new Votes();var full=new Votes();var neighbors=new Votes();var samePosition=new Votes();
        var stable=new Dictionary<string,string>();
        foreach(var spec in refs.GroupBy(x=>x.En).Select(g=>g.First())){
            foreach(var row in spec.Corpus){
                string label,prev;
                spec.Changes.TryGetValue(row.Key,out label);
                if(stable.TryGetValue(row.Hash,out prev)&&prev!=label)label=null;
                stable[row.Hash]=label;
            }
            foreach(var item in file.Corpus){
                string digest;
                if(spec.English.TryGetValue(item.Key,out digest)&&digest==item.Hash)
                    samePosition.Add(item.Key,spec.Changes[item.Key]);
            }
            if(SameStructure(spec.Corpus,file.Corpus)){
                for(int i=0;i<file.Corpus.Count;i++){
                    string label;spec.Changes.TryGetValue(spec.Corpus[i].Key,out label);
                    entire.Add(file.Corpus[i].Key,label);
                }
            }
            Insertions(spec,file,neighbors);
            foreach(var pair in Blocks(spec)){
                Span a=pair.Value,b;
                if(a==null||!input.TryGetValue(pair.Key,out b)||b==null||a.Length!=b.Length)continue;
                var votes=pair.Key[0]=='D'?dialogs:(pair.Key[0]=='G'||pair.Key[0]=='N')?full:neighbors;
                for(int i=0;i<a.Length;i++){
                    var before=a.Rows[a.Start+i];var after=b.Rows[b.Start+i];
                    string label;spec.Changes.TryGetValue(before.Key,out label);
                    if(before.Hash==after.Hash)votes.Add(after.Key,label);
                }
            }
        }
        foreach(var row in file.Corpus){
            string label,here,consistent;
            bool direct=samePosition.Get(row.Key,out here);
            if(!entire.Get(row.Key,out label)&&!full.Get(row.Key,out label)&&!neighbors.Get(row.Key,out label)&&!dialogs.Get(row.Key,out label)){
                if(!direct)continue;
                if(!stable.TryGetValue(row.Hash,out consistent)||consistent!=here)label=null;
                else label=here;
            }
            if(label==null){if(direct)file.Skipped++;continue;}
            if(!direct||here!=label)file.Relocated++;
            file.Changes.Add(row.Key,label);
            file.English.Add(row.Key,row.Hash);
        }
        file.Count=file.Changes.Count;
    }
}
}