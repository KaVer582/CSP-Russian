using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;

namespace CspRussian {
internal static class Layout {
    internal const string Standard=@"resource\english";
    static readonly HashSet<string> containers=new HashSet<string>(new[]{
        "resource","resources","data","bin","x64","application","app","locales","locale",
        "lang","lng","language","languages","localization","i18n","ui","common","assets","win64","res","content","support","l10n","strings","languagepacks","packs","translations","paint"
    },StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> english=new HashSet<string>(new[]{
        "english","en","en-us","en_us","eng","en-gb","en_gb"
    },StringComparer.OrdinalIgnoreCase);

    internal static string Find(string root,Profile p){
        string core=p.Files.Single(x=>x.Name.StartsWith("742DEA58",StringComparison.OrdinalIgnoreCase)).Name;
        var found=new List<string>();
        var paths=new Queue<Tuple<string,int>>();
        paths.Enqueue(Tuple.Create(root,0));
        int left=128;
        while(paths.Count!=0){
            var it=paths.Dequeue();
            SafePath.Tree(it.Item1);
            foreach(string path in Directory.EnumerateDirectories(it.Item1)){
                string name=Path.GetFileName(path);
                if(!english.Contains(name)&&!containers.Contains(name))continue;
                Util.Require(--left>=0,"Слишком много папок с ресурсами. Укажите папку самой программы.");
                SafePath.Plain(path,true);
                if(english.Contains(name)){
                    if(File.Exists(Path.Combine(path,core)))found.Add(path);
                }
                else if(it.Item2<4)paths.Enqueue(Tuple.Create(path,it.Item2+1));
            }
        }
        Util.Require(found.Count>0,"Не найдено английское меню Paint. Проверьте папку программы и наличие языка English. При необходимости восстановите файлы Paint.");
        Util.Require(found.Count==1,"Найдено несколько папок с английским меню. Нельзя определить активную. Файлы не изменены. Проверьте установку Paint.");
        var selected=found.Single();
        Util.Require(selected.Length<212,"Путь к ресурсам слишком длинный. Выберите установку с более коротким путём.");
        SafePath.Tree(selected);
        return selected;
    }

    internal static bool Default(Finding s){
        return string.Equals(s.Target,Path.Combine(s.Folder,Standard),StringComparison.OrdinalIgnoreCase);
    }

    // Only read the file location of Paint itself. Never launch the application.
    internal static List<string> Active(){
        var dirs=new List<string>();
#if !TEST
        foreach(var proc in Process.GetProcessesByName("CLIPStudioPaint")){
            using(proc)try{
                string exe=proc.MainModule.FileName;
                if(!string.Equals(Path.GetFileName(exe),Detect.Paint,StringComparison.OrdinalIgnoreCase))continue;
                string dir=SafePath.Normal(Path.GetDirectoryName(exe));
                if(!dirs.Contains(dir,StringComparer.OrdinalIgnoreCase))dirs.Add(dir);
            }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
             catch(IOException){}catch(InvalidDataException){}catch(UnauthorizedAccessException){}
             catch(NotSupportedException){}catch(ArgumentException){}
        }
#endif
        return dirs;
    }

    internal static Finding Choose(Profile p,List<string> candidates,List<string> active){
        var all=active.Concat(candidates).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if(all.Count<2)return Detect.Scan(all.FirstOrDefault(),p);
        return new Finding{Version="—",Choices=all,Active=active,
            Detail="Обнаружено несколько копий Paint. Выберите ту, которую запускаете для работы."};
    }

    internal static string Advice(Finding selected,List<string> active){
        if(active.Count>1)return "Открыты разные копии Paint. Закройте лишние и повторите проверку, оставив только нужную.";
        if(active.Count==0)return "Откройте редактор Paint привычным способом и нажмите «Проверить снова». Если он уже открыт, проверьте, что это редактор, а не окно CLIP STUDIO.";
        if(!string.IsNullOrEmpty(selected.Folder)&&!string.Equals(active[0],selected.Folder,StringComparison.OrdinalIgnoreCase))
            return "Открыта другая копия Paint. Вернитесь к проверке и выберите папку запущенного редактора. Перед установкой закройте обе программы.";
        if(selected.Action==Mode.Install)return "В этой копии редактора нет установленного перевода. Сохраните работу, закройте Paint и CLIP STUDIO и вернитесь к проверке.";
        if(selected.Action==Mode.Remove||selected.Action==Mode.Legacy)
            return "Перевод найден в запущенной копии. Проверьте, что выбран English. Полностью закройте редактор и запустите его снова. Проверьте меню «Файл» и «Слой». Окно запуска CLIP STUDIO остаётся на исходном языке.";
        return selected.Detail;
    }
}
}