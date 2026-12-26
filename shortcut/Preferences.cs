using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;

namespace SuiFu {
    // Use Win32 virtual keys so saved bindings do not depend on localised
    // key names or the active keyboard layout. MOD_NOREPEAT is added at bind.
    internal struct Chord:IEquatable<Chord> {
        public readonly uint Mods,Key;
        public static readonly Chord Default=new Chord(3,0x4c);
        public Chord(uint mods,uint vk){Mods=mods;Key=vk;}
        public bool Valid {
            get{
                bool function=Key>=0x70&&Key<=0x7b;
                bool key=function||Key>=0x41&&Key<=0x5a||Key>=0x30&&Key<=0x39;
                // Keep common editing shortcuts such as Ctrl+C available.
                return key&&(Mods==3||Mods==5||Mods==6||Mods==7||function&&(Mods==1||Mods==2));
            }
        }
        public string[] Labels(){
            var keys=new List<string>();
            if((Mods&2)!=0)keys.Add("Ctrl");
            if((Mods&1)!=0)keys.Add("Alt");
            if((Mods&4)!=0)keys.Add("Shift");
            keys.Add(Key>=0x70?"F"+(Key-0x6f).ToString(CultureInfo.InvariantCulture):((char)Key).ToString());
            return keys.ToArray();
        }
        public override string ToString(){return string.Join(" + ",Labels());}
        public bool Equals(Chord other){return Key==other.Key&&Mods==other.Mods;}
    }
    internal sealed class Preferences {
        public readonly bool Enabled;
        public readonly Chord Binding;
        public Preferences(bool enabled,Chord binding){Enabled=enabled;Binding=binding;}
        public static Preferences Read(string home){
            try{
                var path=Path.Combine(home,"settings.ini");
                if(File.Exists(path)&&new FileInfo(path).Length<=512){
                    var values=File.ReadAllText(path).Trim().Split(',');
                    uint mods,vk;
                    if(values.Length==3&&(values[0]=="1"||values[0]=="0")&&
                       uint.TryParse(values[1],NumberStyles.None,CultureInfo.InvariantCulture,out mods)&&
                       uint.TryParse(values[2],NumberStyles.None,CultureInfo.InvariantCulture,out vk)){
                        var chord=new Chord(mods,vk);
                        if(chord.Valid)return new Preferences(values[0]=="1",chord);
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
            return new Preferences(true,Chord.Default);
        }
        public bool Save(string home){
            string tmp=null;
            try{
                Directory.CreateDirectory(home);
                var path=Path.Combine(home,"settings.ini");
                tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                File.WriteAllText(tmp,string.Format(CultureInfo.InvariantCulture,"{0},{1},{2}",Enabled?1:0,Binding.Mods,Binding.Key));
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
                return true;
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
            finally{try{if(tmp!=null&&File.Exists(tmp))File.Delete(tmp);}catch{}}
            return false;
        }
    }
    internal interface IIsland:IDisposable {
        bool Recording{get;}
        void Sync(string warning);
        void Reveal();
        void SetCapturing(bool active,string message=null,bool warn=false);
    }
}
