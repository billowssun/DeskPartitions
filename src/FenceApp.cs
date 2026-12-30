using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualBasic;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyVersion("1.3.0.0")]
[assembly: System.Reflection.AssemblyProduct("DeskPartitions")]
[assembly: System.Reflection.AssemblyTitle("桌面分区")]

namespace DesktopFences
{
    static class Native
    {
        public const uint ShgfiIcon = 0x100;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct ShFileInfo
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SHGetFileInfo(string path, uint attr, ref ShFileInfo info, uint cb, uint flags);

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern void SHChangeNotify(uint eventId, uint flags, string item1, IntPtr item2);
    }

    [DataContract]
    public class FrameModel
    {
        [DataMember] public string Id;
        [DataMember] public string Name;
        [DataMember] public int X;
        [DataMember] public int Y;
        [DataMember] public int ManualWidth;
        [DataMember] public int ManualHeight;
        [DataMember] public int Alignment;
        [DataMember] public int IconSize;
        [DataMember] public List<string> Items = new List<string>();
    }

    [DataContract]
    public class AppConfig
    {
        [DataMember] public bool Autostart;
        [DataMember] public bool Topmost;
        [DataMember] public string Color;
        [DataMember] public int Opacity;
        [DataMember] public bool ToldTray;
        [DataMember] public List<FrameModel> Frames;

        public static AppConfig CreateDefault()
        {
            AppConfig cfg = new AppConfig();
            cfg.Autostart = false;
            cfg.Topmost = true;
            cfg.Color = "#F4F1EA";
            cfg.Opacity = 96;
            cfg.ToldTray = false;
            cfg.Frames = new List<FrameModel>();
            return cfg;
        }
    }

    static class Store
    {
        public static string Root()
        {
#if PORTABLE
            string dir = Path.Combine(Application.StartupPath, "Data");
#else
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "桌面分区");
#endif
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string ConfigPath()
        {
            return Path.Combine(Root(), "config.json");
        }

        static AppConfig ReadConfig(string path)
        {
            var ser=new DataContractJsonSerializer(typeof(AppConfig));
            using(var fs=File.OpenRead(path)){
                var cfg=(AppConfig)ser.ReadObject(fs);
                if(cfg==null||cfg.Frames==null)throw new InvalidDataException();
                var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var f in cfg.Frames){
                    Guid id;
                    if(f==null||!Guid.TryParseExact(f.Id,"N",out id))throw new InvalidDataException();
                    if(string.IsNullOrWhiteSpace(f.Name))f.Name="未命名分区";
                    if(f.Alignment<0||f.Alignment>8)f.Alignment=0;
                    if(f.IconSize!=0&&(f.IconSize<24||f.IconSize>128))f.IconSize=0;
                    f.Items=(f.Items??new List<string>()).Where(i=>Desk.Valid(i)&&seen.Add(i)).ToList();
                }
                cfg.Color=Files.ToHex(Files.Parse(cfg.Color,Color.FromArgb(244,241,234)));
                if(cfg.Opacity<60||cfg.Opacity>100)cfg.Opacity=96;
                return cfg;
            }
        }
        public static AppConfig Load()
        {
            string path=ConfigPath();
            if(!File.Exists(path)&&!File.Exists(path+".bak"))return AppConfig.CreateDefault();
            try{return ReadConfig(path);}
            catch(Exception){
                var cfg=ReadConfig(path+".bak");
                if(File.Exists(path))File.Copy(path,path+".damaged-"+DateTime.Now.ToString("yyyyMMddHHmmss"));
                File.Copy(path+".bak",path,true);
                string root=Path.Combine(Root(),"frames");
                if(Directory.Exists(root))foreach(string folder in Directory.GetDirectories(root)){
                    string key=Path.GetFileName(folder);
                    Guid id;
                    if(Guid.TryParseExact(key,"N",out id)&&!cfg.Frames.Any(f=>f.Id==key)&&Directory.EnumerateFileSystemEntries(folder).Any())
                        cfg.Frames.Add(new FrameModel{Id=key,Name="已恢复的分区",X=120,Y=100+cfg.Frames.Count*30});
                }
                return cfg;
            }
        }
        public static void Save(AppConfig cfg)
        {
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(AppConfig));
            string path = ConfigPath();
            string tmp = path + ".tmp";
            using (FileStream fs = File.Create(tmp))
            {
                ser.WriteObject(fs, cfg);
            }
            if(File.Exists(path)){File.Replace(tmp,path,path+".bak");return;}
            File.Move(tmp, path);
        }
    }

    // The icon layer of the desktop. Files are never moved to hide them: this view is only told
    // which entries not to draw, so every file dialog still finds them in the desktop folder.
    public static class DesktopView
    {
        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Services { void QueryService(ref Guid service,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out Browser browser); }

        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Browser {
            void GetWindow(); void Help(); void InsertMenus(); void SetMenu(); void RemoveMenus(); void Status();
            void Enable(); void Translate(); void Browse(); void Stream(); void Control(); void Send();
            void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);
        }
        [ComImport, Guid("cde725b0-ccc9-4519-917e-325d72fab4ce"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Folder {
            void Current(); void SetMode(); void GetFolder();
            void Item(int index,out IntPtr pidl);
            void ItemCount(uint flags,out int count);
        }
        [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Window { void GetWindow(out IntPtr hwnd); }

        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern bool SHGetPathFromIDListW(IntPtr pidl,System.Text.StringBuilder path);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string title);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr h,out uint process);
        delegate void Heard(IntPtr hook,uint what,IntPtr h,int part,int child,uint thread,uint time);
        [DllImport("user32.dll")]
        static extern IntPtr SetWinEventHook(uint first,uint final,IntPtr module,Heard heard,uint process,uint thread,uint flags);
        [DllImport("user32.dll")]
        static extern bool UnhookWinEvent(IntPtr hook);

        // Raised when Explorer draws an icon again, for example after F5 or when a program saves by replacing a file.
        public static event Action Drawn;
        public static event Action Foreground;
        static IntPtr list,hook,fgHook;
        static readonly Heard heard=delegate(IntPtr source,uint what,IntPtr h,int part,int child,uint thread,uint time){
            if(h==list&&Drawn!=null)Drawn();
        };
        static readonly Heard fgHeard=delegate(IntPtr source,uint what,IntPtr h,int part,int child,uint thread,uint time){
            if(h!=IntPtr.Zero&&IsDesktop(h)&&Foreground!=null)Foreground();
        };

        static void Free(object com){if(com!=null&&Marshal.IsComObject(com))Marshal.ReleaseComObject(com);}
        static object FindDesktop()
        {
            object shell=null,windows=null,desk=null;
            Browser browser=null;
            try{
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                windows=((dynamic)shell).Windows();
                object loc=0,root=null,view;
                int hwnd=0;
                desk=((dynamic)windows).FindWindowSW(ref loc,ref root,8,out hwnd,1);
                if(desk==null)throw new COMException("The desktop is not ready.");
                Guid sid=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"),iid=typeof(Browser).GUID;
                ((Services)desk).QueryService(ref sid,ref iid,out browser);
                browser.QueryActiveShellView(out view);
                return view;
            }finally{Free(browser);Free(desk);Free(windows);Free(shell);}
        }
        static bool Listen(object view)
        {
            IntPtr host;
            ((Window)view).GetWindow(out host);
            IntPtr now=FindWindowEx(host,IntPtr.Zero,"SysListView32",null);
            if(now==list)return false;
            Ignore();
            if(now==IntPtr.Zero)return true;
            uint process,thread=GetWindowThreadProcessId(now,out process);
            list=now;
            hook=SetWinEventHook(0x8000,0x8000,IntPtr.Zero,heard,process,thread,0);
            if(fgHook==IntPtr.Zero)fgHook=SetWinEventHook(0x0003,0x0003,IntPtr.Zero,fgHeard,0,0,0);
            return true;
        }
        public static void Ignore()
        {
            if(hook!=IntPtr.Zero)UnhookWinEvent(hook);
            if(fgHook!=IntPtr.Zero)UnhookWinEvent(fgHook);
            hook=fgHook=list=IntPtr.Zero;
        }
        // The files Explorer is showing on the desktop. "fresh" is set when it has just built a new desktop.
        public static HashSet<string> Shown(out bool fresh)
        {
            object view=FindDesktop();
            try{
                fresh=Listen(view);
                var folder=(Folder)view;
                var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var path=new System.Text.StringBuilder(260);
                int n;
                folder.ItemCount(2,out n);
                for(int i=0;i<n;i++){
                    IntPtr id;
                    folder.Item(i,out id);
                    try{if(SHGetPathFromIDListW(id,path))result.Add(path.ToString());}
                    finally{Marshal.FreeCoTaskMem(id);}
                }
                return result;
            }finally{Free(view);}
        }
        // Each message is delivered on its own (0x1000). Windows merges a burst into one "read the folder again".
        // Folders also use the plain delete event, which leaves windows opened inside them alone.
        public static void Conceal(IEnumerable<string> paths)
        {
            foreach(string path in paths)Native.SHChangeNotify(0x4,0x1005,path,IntPtr.Zero);
        }
        public static void Reveal(IEnumerable<string> paths)
        {
            foreach(string path in paths){
                if(Directory.Exists(path))Native.SHChangeNotify(0x8,0x1005,path,IntPtr.Zero);
                else if(File.Exists(path))Native.SHChangeNotify(0x2,0x1005,path,IntPtr.Zero);
            }
        }
        // Makes Explorer read the whole folder again, which brings every icon back.
        public static void Reread(string folder){Native.SHChangeNotify(0x1000,0x1005,folder,IntPtr.Zero);}
        // An Explorer window already open on the desktop folder hears the same message, so let it read the folder again.
        public static void RefreshWindows()
        {
            object shell=null,windows=null;
            try{
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                windows=((dynamic)shell).Windows();
                foreach(object window in (System.Collections.IEnumerable)windows){
                    try{if(Desk.Same((string)((dynamic)window).Document.Folder.Self.Path,Desk.Dir))((dynamic)window).Refresh();}
                    catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
                    finally{Free(window);}
                }
            }finally{Free(windows);Free(shell);}
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,int cmd);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint kind);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int length);
        static bool IsDesktop(IntPtr h)
        {
            var name=new System.Text.StringBuilder(80);
            GetClassName(h,name,80);
            return name.ToString()=="Progman"||name.ToString()=="WorkerW";
        }
        [DllImport("oleacc.dll")]
        static extern int AccessibleObjectFromPoint(Point p,[MarshalAs(UnmanagedType.IUnknown)] out object found,[MarshalAs(UnmanagedType.Struct)] out object child);
        static bool OnIcon(Point p)
        {
            object found=null,child;
            try{return AccessibleObjectFromPoint(p,out found,out child)==0&&child is int&&(int)child>0;}
            catch(Exception){return false;}
            finally{Free(found);}
        }
        // An empty spot of the desktop. Icons such as a folder or the recycle bin take a drop themselves.
        public static bool Under(Point p){return IsDesktop(GetAncestor(WindowFromPoint(p),2))&&!OnIcon(p);}
        static IntPtr last;
        static bool desktop;
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string name,string title);
        [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr64(IntPtr h,int index,IntPtr value);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetWindowLong32(IntPtr h,int index,int value);
        [DllImport("user32.dll")] static extern IntPtr BeginDeferWindowPos(int count);
        [DllImport("user32.dll")] static extern IntPtr DeferWindowPos(IntPtr batch,IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll")] static extern bool EndDeferWindowPos(IntPtr batch);
        static void SetOwner(IntPtr h,IntPtr owner){
            if(IntPtr.Size==8)SetWindowLongPtr64(h,-8,owner);
            else SetWindowLong32(h,-8,owner.ToInt32());
        }
        public static IntPtr DesktopHost(){
            IntPtr prog=FindWindow("Progman",null);
            if(prog!=IntPtr.Zero&&FindWindowEx(prog,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero)return prog;
            IntPtr w=IntPtr.Zero;
            while((w=FindWindowEx(IntPtr.Zero,w,"WorkerW",null))!=IntPtr.Zero)
                if(FindWindowEx(w,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero)return w;
            return prog;
        }
        // Make the desktop window the Win32 owner of each frame so the window manager
        // keeps frames above the desktop in the same DWM frame (zero flicker on desktop click and Win+D).
        public static void Pin(Form f,bool enable){
            if(f==null||f.IsDisposed||!f.IsHandleCreated)return;
            IntPtr want=enable?DesktopHost():IntPtr.Zero;
            if(enable&&want==IntPtr.Zero)return;
            if(GetWindow(f.Handle,4)!=want)SetOwner(f.Handle,want);
        }
        public static void Follow(IEnumerable<Form> frames)
        {
            if(App.Config.Topmost)return;
            IntPtr host=DesktopHost();
            if(host!=IntPtr.Zero){
                foreach(Form f in frames){
                    if(f.IsDisposed||!f.IsHandleCreated)continue;
                    if(GetWindow(f.Handle,4)!=host)SetOwner(f.Handle,host);
                }
            }
            IntPtr h=GetForegroundWindow();
            if(h!=last){
                last=h;
                desktop=IsDesktop(h);
            }
            if(!desktop||h==IntPtr.Zero)return;
            var lift=new List<IntPtr>();
            foreach(Form f in frames){
                if(!f.Visible||f.IsDisposed)continue;
                IntPtr current=f.Handle;
                for(int i=0;i<1500;i++){
                    current=GetWindow(current,3);
                    if(current==IntPtr.Zero)break;
                    if(current!=h)continue;
                    lift.Add(f.Handle);
                    break;
                }
            }
            if(lift.Count==0)return;
            IntPtr above=GetWindow(h,3);
            if(lift.Count==1){SetWindowPos(lift[0],above,0,0,0,0,0x0013|0x0200);return;}
            IntPtr batch=BeginDeferWindowPos(lift.Count);
            if(batch==IntPtr.Zero)return;
            foreach(IntPtr fh in lift)batch=DeferWindowPos(batch,fh,above,0,0,0,0,0x0013|0x0200);
            if(batch!=IntPtr.Zero)EndDeferWindowPos(batch);
        }
    }

    // Which desktop entries belong to which frame. The files themselves stay in the desktop folder.
    static class Desk
    {
        public static string Dir=Locate();
        public static string Shared=Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory,Environment.SpecialFolderOption.DoNotVerify);
        static string Locate(){return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolderOption.DoNotVerify);}
        static readonly TimeSpan Grace=TimeSpan.FromMinutes(2);

        sealed class Rename{public string From,To;public DateTime At;}
        static readonly List<Rename> renames=new List<Rename>();
        static readonly Dictionary<string,DateTime> missing=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
        static readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
        static readonly System.Windows.Forms.Timer settle=new System.Windows.Forms.Timer{Interval=200};
        static readonly System.Windows.Forms.Timer redraw=new System.Windows.Forms.Timer{Interval=30};
        static Dictionary<string,int> tries=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        static readonly List<string> none=new List<string>();
        static int calm,beat;
        static bool waiting,dirty,hid;
        static Control window;
        public static bool Same(string a,string b){return a!=null&&b!=null&&string.Equals(a.TrimEnd('\\'),b.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);}
        public static bool Exists(string path){return File.Exists(path)||Directory.Exists(path);}
        // Entries are kept by name. Only icons from the shared public desktop need their full path.
        public static string Full(string item){return Path.Combine(Dir,item);}
        static string Key(string path){return Same(Path.GetDirectoryName(path),Dir)?Path.GetFileName(path):path;}
        public static bool Holds(string path)
        {
            string parent=Path.GetDirectoryName(path);
            return Same(parent,Dir)||Same(parent,Shared);
        }
        public static bool Valid(string item)
        {
            try{return !string.IsNullOrWhiteSpace(item)&&Holds(Full(item));}
            catch(Exception){return false;}
        }

        public static void Assign(FrameModel frame,string path)
        {
            Unassign(path);
            frame.Items.Add(Key(path));
        }
        public static void Unassign(string path)
        {
            string key=Key(path);
            foreach(FrameModel f in App.Config.Frames)f.Items.RemoveAll(i=>Same(i,key));
            missing.Remove(key);
        }
        public static List<string> Paths(FrameModel frame)
        {
            return frame.Items.Select(Full).Where(Exists).Concat(Leftovers(frame)).ToList();
        }

        // Versions before 1.2 moved files into private folders next to the settings.
        static string OldFolder(FrameModel frame){return Path.Combine(Store.Root(),"frames",frame.Id);}
        static bool IsJunk(string path)
        {
            string name=Path.GetFileName(path);
            return Same(name,"desktop.ini")||Same(name,"Thumbs.db")||name.StartsWith("~$");
        }
        public static List<string> Leftovers(FrameModel frame)
        {
            string old=OldFolder(frame);
            return Directory.Exists(old)?Directory.GetFileSystemEntries(old).Where(p=>!IsJunk(p)).ToList():new List<string>();
        }
        // Put those files back on the desktop and keep them in the same frame. A file that is open elsewhere
        // stays where it is, remains visible in its frame, and is tried again later. An emptied folder is
        // removed on the next start, so a program still saving to the old path does not fail.
        public static void Migrate(bool starting)
        {
            var moved=new List<string>();
            waiting=false;
            foreach(FrameModel frame in App.Config.Frames){
                string old=OldFolder(frame);
                try{
                    if(!Directory.Exists(old)||!Same(Path.GetPathRoot(old),Path.GetPathRoot(Dir)))continue;
                    if(starting&&!Directory.EnumerateFileSystemEntries(old).Any()){Directory.Delete(old);continue;}
                    foreach(string path in Leftovers(frame)){
                        try{
                            string now=Files.MoveToDesktop(path);
                            Assign(frame,now);
                            moved.Add(now);
                        }
                        catch(Exception ex){waiting=true;System.Diagnostics.Debug.WriteLine(ex);}
                    }
                }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
            }
            if(moved.Count==0)return;
            App.SaveSettings();
            Send(moved,none);
        }

        public static void Start(Control ui)
        {
            IntPtr handle=ui.Handle; // folder events are raised on the thread of this window
            window=ui;
            settle.Tick+=delegate{settle.Stop();Settle();};
            redraw.Tick+=delegate{redraw.Stop();Sync(false);};
            DesktopView.Drawn+=delegate{calm=0;redraw.Start();};
            DesktopView.Foreground+=delegate{App.FollowDesktop();};
            Watch();
            Settle();
        }
        static void Watch()
        {
            foreach(FileSystemWatcher old in watchers)old.Dispose();
            watchers.Clear();
            foreach(string dir in new[]{Dir,Shared}){
                try{
                    var w=new FileSystemWatcher(dir);
                    w.NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName;
                    w.SynchronizingObject=window;
                    w.Created+=delegate(object sender,FileSystemEventArgs e){Arrived(e.FullPath);};
                    w.Deleted+=delegate{Changed();};
                    w.Renamed+=delegate(object sender,RenamedEventArgs e){
                        renames.Add(new Rename{From=e.OldFullPath,To=e.FullPath,At=DateTime.UtcNow});
                        Arrived(e.FullPath);
                    };
                    w.Error+=delegate{
                        try{w.EnableRaisingEvents=false;w.EnableRaisingEvents=true;}
                        catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
                        Changed();
                    };
                    w.EnableRaisingEvents=true;
                    watchers.Add(w);
                }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
            }
        }
        // The desktop folder can move while the program runs, for example when OneDrive takes it over.
        // Entries are kept by name, so they only have to be looked up in the new place.
        static bool Moved()
        {
            string now=Locate();
            if(now.Length==0||Same(now,Dir))return false;
            Dir=now;
            missing.Clear();
            Watch();
            return true;
        }
        // Without the frames nobody would see these files, so hand every icon back to the desktop.
        public static void Stop()
        {
            foreach(FileSystemWatcher w in watchers)w.Dispose();
            watchers.Clear();
            settle.Stop();redraw.Stop();
            DesktopView.Ignore();
            DesktopView.Reread(Dir);
            DesktopView.Reread(Shared);
        }
        static HashSet<string> Grouped(){return new HashSet<string>(App.Config.Frames.SelectMany(f=>f.Items).Select(Full),StringComparer.OrdinalIgnoreCase);}
        static void Changed(){calm=0;settle.Stop();settle.Start();}
        // Programs often save by replacing the file. Explorer needs a moment before it draws the new one,
        // so a message sent right now keeps a grouped icon from flashing up.
        static void Arrived(string path)
        {
            FrameModel frame=App.Config.Frames.Find(f=>f.Items.Any(i=>Same(i,Key(path))));
            if(frame!=null){
                Assign(frame,path); // the name may have changed between upper and lower case
                Send(new List<string>{path},none);
            }
            Changed();
        }

        // Follow renames, and forget an entry once its file has been gone for a while. The delay matters:
        // many programs save by removing the old file and putting a new one in its place.
        public static void Settle()
        {
            bool changed=false,online=Directory.Exists(Dir);
            DateTime now=DateTime.UtcNow;
            var renamed=new List<string>();
            foreach(FrameModel frame in App.Config.Frames){
                foreach(string item in frame.Items.ToArray()){
                    string path=Full(item);
                    if(Exists(path)){missing.Remove(item);continue;}
                    foreach(Rename r in renames)if(Same(r.From,path))path=r.To;
                    if(!Same(path,Full(item))&&Exists(path)&&Holds(path)&&!App.Config.Frames.Any(f=>f.Items.Any(i=>Same(Full(i),path)))){
                        frame.Items.Add(Key(path));
                        renamed.Add(path);
                        changed=true;
                    }
                    DateTime since;
                    if(!missing.TryGetValue(item,out since))missing[item]=now;
                    else if(online&&now-since>Grace){
                        frame.Items.Remove(item);
                        missing.Remove(item);
                        changed=true;
                    }
                }
            }
            renames.RemoveAll(r=>now-r.At>TimeSpan.FromSeconds(10));
            if(changed)App.RequestSave();
            if(renamed.Count>0)Send(renamed,none);
            App.ReloadFrames();
            redraw.Start();
        }

        // An open Office document has a hidden "~$" companion. Keep it out of sight together with the document.
        static bool IsCompanion(string path,ICollection<string> grouped)
        {
            string name=Path.GetFileName(path);
            if(!name.StartsWith("~$")&&!name.StartsWith(".~"))return false;
            string rest=name.Substring(2);
            return rest.Length>0&&grouped.Select(Path.GetFileName).Any(n=>n.EndsWith(rest,StringComparison.OrdinalIgnoreCase)&&n.Length-rest.Length<=2);
        }
        // Hand icons back to the desktop.
        public static void Reveal(List<string> paths)
        {
            Send(none,paths);
            redraw.Start();
        }
        static void Send(List<string> hide,List<string> show)
        {
            calm=0;
            dirty=true;
            hid|=hide.Count>0;
            DesktopView.Conceal(hide);
            DesktopView.Reveal(show);
        }
        // Compare the screen with the disk: files that are not drawn, and icons whose file is gone.
        static void Compare(HashSet<string> shown,HashSet<string> grouped,List<string> lost,List<string> gone)
        {
            foreach(string dir in new[]{Dir,Shared}){
                if(!Directory.Exists(dir))continue; // offline, so there is nothing to compare with
                var disk=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(FileSystemInfo i in new DirectoryInfo(dir).GetFileSystemInfos()){
                    disk.Add(i.FullName);
                    if((i.Attributes&(FileAttributes.Hidden|FileAttributes.System))==0&&!grouped.Contains(i.FullName)&&!shown.Contains(i.FullName))lost.Add(i.FullName);
                }
                gone.AddRange(shown.Where(p=>Same(Path.GetDirectoryName(p),dir)&&!grouped.Contains(p)&&!disk.Contains(p)));
            }
        }
        // The one rule: the desktop shows what is in the desktop folder, except what is in a frame.
        // For about a second after one of our messages Explorer misses every other change in that folder.
        // So once things have calmed down, a full pass compares everything and repeats what got lost.
        static void Sync(bool full)
        {
            HashSet<string> grouped=Grouped();
            if(App.Exiting||grouped.Count==0&&!dirty)return;
            try{
                bool fresh,settled=calm>=Calm;
                HashSet<string> shown=DesktopView.Shown(out fresh);
                if(fresh){full=false;calm=0;} // let Explorer fill a new desktop first
                List<string> hide=shown.Where(p=>grouped.Contains(p)||IsCompanion(p,grouped)).ToList(),show=new List<string>();
                if(full){
                    Compare(shown,grouped,show,hide);
                    var again=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
                    foreach(string p in hide.Concat(show)){
                        int n;
                        tries.TryGetValue(p,out n);
                        again[p]=n+1;
                    }
                    tries=again;
                    hide.RemoveAll(p=>tries[p]>4); // leave alone what Explorer keeps refusing
                    show.RemoveAll(p=>tries[p]>4);
                }
                if(hide.Count+show.Count>0){Send(hide,show);return;}
                if(!full||!settled)return;
                dirty=false;
                if(hid)DesktopView.RefreshWindows();
                hid=false;
            }catch(Exception ex){beat=16;System.Diagnostics.Debug.WriteLine(ex);} // Explorer is starting or busy: again in a second
        }
        const int Calm=6;
        // Runs four times a second. The full pass comes 1.5 s after the last change, and at least every
        // five seconds in case Explorer restarted, or ten while changes keep coming in.
        public static void Tick()
        {
            calm++;beat++;
            if(calm!=Calm&&beat<(calm>Calm?20:40))return;
            beat=0;
            bool moved=Moved(),retry=waiting;
            if(retry)Migrate(false);
            if(moved||retry||missing.Count>0)Settle();
            Sync(true);
        }
    }

    static class Files
    {
        public static void Open(Form owner,string path){
            Environment.SetEnvironmentVariable("ELECTRON_RUN_AS_NODE",null);
            try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});}
            catch(Exception ex){MessageBox.Show(owner,ex.Message,"无法打开");}
        }
        public static string UniqueDestination(string folder, string fileName)
        {
            string dest = Path.Combine(folder, fileName);
            if (!File.Exists(dest) && !Directory.Exists(dest)) return dest;
            string baseName = Path.GetFileNameWithoutExtension(fileName);
            string ext = Path.GetExtension(fileName);
            for (int i = 1; i < 40; i++)
            {
                string suffix = i == 1 ? " - 副本" : " - 副本 (" + i + ")";
                string candidate = Path.Combine(folder, baseName + suffix + ext);
                if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
            }
            throw new IOException("重名太多");
        }

        // A frame only groups what is on the desktop, so anything dropped from elsewhere goes there first.
        public static string MoveToDesktop(string source)
        {
            string from=Path.GetFullPath(source).TrimEnd('\\');
            if(!Desk.Exists(from))throw new FileNotFoundException("文件已移动或不存在",source);
            if((Desk.Dir.TrimEnd('\\')+"\\").StartsWith(from+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("不能移动桌面文件夹本身");
            string dest=UniqueDestination(Desk.Dir,Path.GetFileName(from));
            if(Directory.Exists(from))Directory.Move(from,dest);
            else File.Move(from,dest);
            return dest;
        }

        [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern IntPtr ILCreateFromPathW(string path);
        [DllImport("shell32.dll")] static extern IntPtr ILFindLastID(IntPtr id);
        [DllImport("shell32.dll")] static extern int SHOpenFolderAndSelectItems(IntPtr folder,uint count,[In,MarshalAs(UnmanagedType.LPArray)] IntPtr[] items,uint flags);
        // Open the desktop folder with the files of one frame selected.
        public static void ShowInFolder(Form owner,IEnumerable<string> paths)
        {
            List<IntPtr> ids=paths.Where(p=>Desk.Same(Path.GetDirectoryName(p),Desk.Dir)).Select(ILCreateFromPathW).Where(i=>i!=IntPtr.Zero).ToList();
            IntPtr folder=ILCreateFromPathW(Desk.Dir);
            try{
                if(ids.Count==0||folder==IntPtr.Zero||SHOpenFolderAndSelectItems(folder,(uint)ids.Count,ids.Select(ILFindLastID).ToArray(),0)!=0)Open(owner,Desk.Dir);
            }finally{
                foreach(IntPtr id in ids)Marshal.FreeCoTaskMem(id);
                Marshal.FreeCoTaskMem(folder);
            }
        }

        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; public SIZE(int w, int h) { cx = w; cy = h; } }
        [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public ushort bmPlanes, bmBitsPixel; public IntPtr bmBits; }
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm); }
        [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
        static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr hObject, int cbBuffer, ref BITMAP bm);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr hdc, IntPtr hbmp, uint start, uint lines, IntPtr bits, ref BITMAPINFO bmi, uint usage);
        [StructLayout(LayoutKind.Sequential)] struct BITMAPINFOHEADER {
            public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount;
            public uint biCompression, biSizeImage; public int biXPelsPerMeter, biYPelsPerMeter; public uint biClrUsed, biClrImportant;
        }
        [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public BITMAPINFOHEADER bmiHeader; public uint bmiColors; }
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        public static int DesktopIconSize()
        {
            try {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Bags\1\Desktop", false)) {
                    if (key != null) {
                        object v = key.GetValue("IconSize");
                        if (v is int) {
                            int sz = (int)v;
                            if (sz >= 24 && sz <= 128) return sz;
                        }
                    }
                }
            } catch { }
            return 48;
        }

        static bool DesktopIconsOnly()
        {
            try {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", false)) {
                    if (key != null) { object v = key.GetValue("IconsOnly"); if (v is int && (int)v == 1) return true; }
                }
            } catch { }
            return false;
        }

        static Bitmap BitmapFromHBitmapAlpha(IntPtr hbm)
        {
            BITMAP bm = new BITMAP();
            if (GetObject(hbm, Marshal.SizeOf(typeof(BITMAP)), ref bm) == 0 || bm.bmWidth <= 0 || bm.bmHeight <= 0)
                return Image.FromHbitmap(hbm);
            int w = bm.bmWidth, h = bm.bmHeight;
            var dst = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var data = dst.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            IntPtr hdc = GetDC(IntPtr.Zero);
            try {
                var bmi = new BITMAPINFO();
                bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = w;
                bmi.bmiHeader.biHeight = -h;
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = 0;
                if (GetDIBits(hdc, hbm, 0, (uint)h, data.Scan0, ref bmi, 0) == 0) {
                    dst.UnlockBits(data);
                    dst.Dispose();
                    return Image.FromHbitmap(hbm);
                }
            } finally {
                ReleaseDC(IntPtr.Zero, hdc);
            }
            dst.UnlockBits(data);
            return dst;
        }

        // Load thumbnail preview or icon matching Windows Explorer's desktop view.
        public static Bitmap LoadPreview(string path, int displaySize)
        {
            int px = Math.Min(256, Math.Max(64, displaySize * 2));
            int flags = DesktopIconsOnly() ? 0x4 : 0x0; // SIIGBF_ICONONLY : SIIGBF_RESIZETOFIT
            IShellItemImageFactory factory = null;
            IntPtr hbm = IntPtr.Zero;
            try {
                Guid iid = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");
                if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out factory) == 0 && factory != null) {
                    if (factory.GetImage(new SIZE(px, px), flags, out hbm) == 0 && hbm != IntPtr.Zero)
                        return BitmapFromHBitmapAlpha(hbm);
                }
            } catch (Exception ex) {
                System.Diagnostics.Debug.WriteLine(ex);
            } finally {
                if (hbm != IntPtr.Zero) DeleteObject(hbm);
                if (factory != null && Marshal.IsComObject(factory)) Marshal.ReleaseComObject(factory);
            }
            return LoadIcon(path);
        }

        public static Bitmap LoadIcon(string path)
        {
            Native.ShFileInfo info = new Native.ShFileInfo();
            uint cb = (uint)Marshal.SizeOf(typeof(Native.ShFileInfo));
            Native.SHGetFileInfo(path, 0, ref info, cb, Native.ShgfiIcon);
            if (info.hIcon == IntPtr.Zero) return SystemIcons.Application.ToBitmap();
            try { Icon icon = Icon.FromHandle(info.hIcon);
            Bitmap bitmap = icon.ToBitmap();

            return bitmap; } finally{Native.DestroyIcon(info.hIcon);}
        }

        public static Color Parse(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex) || hex.Length != 7 || hex[0] != '#') return fallback;
            try
            {
                int r = Convert.ToInt32(hex.Substring(1, 2), 16);
                int g = Convert.ToInt32(hex.Substring(3, 2), 16);
                int b = Convert.ToInt32(hex.Substring(5, 2), 16);
                return Color.FromArgb(r, g, b);
            }
            catch
            {
                return fallback;
            }
        }

        public static string ToHex(Color color)
        {
            return "#" + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");
        }

        public static int Clamp(int value)
        {
            if (value < 0) return 0;
            if (value > 255) return 255;
            return value;
        }

        public static Color Shift(Color color, int delta)
        {
            return Color.FromArgb(Clamp(color.R + delta), Clamp(color.G + delta), Clamp(color.B + delta));
        }

        public static bool IsLight(Color color)
        {
            double l = (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255.0;
            return l > 0.62;
        }
    }

#if PORTABLE
    static class Startup
    {
        public static bool IsEnabled(){return false;}
        public static void SetEnabled(bool enabled){}
    }
#else
    static class Startup
    {
        const string ValueName = "桌面分区";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool IsEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
            {
                if (key == null) return false;
                string value = key.GetValue(ValueName) as string;
                return string.Equals(value,"\""+Application.ExecutablePath+"\"",StringComparison.OrdinalIgnoreCase);
            }
        }

        public static void SetEnabled(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key == null) return;
                if (enabled) key.SetValue(ValueName, "\"" + Application.ExecutablePath + "\"");
                else key.DeleteValue(ValueName, false);
            }
        }
    }

#endif
    static class App
    {
        public static AppConfig Config;
        public static HomeForm Home;
        public static bool Exiting;
        static List<FrameForm> frames = new List<FrameForm>();
        static NotifyIcon tray;
        static System.Windows.Forms.Timer saveTimer;
        static bool told;

        public static void Start()
        {
            Config = Store.Load();
            Config.Autostart = Startup.IsEnabled();
            told = Config.ToldTray;
            saveTimer = new System.Windows.Forms.Timer();
            saveTimer.Interval = 400;
            saveTimer.Tick += delegate {saveTimer.Stop();SaveSettings();};
            Home = new HomeForm();
            ApplyTopmost();
            Desk.Migrate(true);
            foreach (FrameModel model in Config.Frames.ToArray()) Open(model, false);
            BuildTray();
            Desk.Start(Home);
        }

        static bool warned;
        public static void SaveSettings(){
            try{Store.Save(Config);warned=false;}
            catch(Exception ex){
                if(!warned){
                    warned=true;
                    MessageBox.Show("未能保存分区设置。请检查磁盘空间和目录权限。"+Environment.NewLine+ex.Message,"桌面分区");
                }
                if(!Exiting){saveTimer.Interval=5000;saveTimer.Start();}
            }
        }
        public static void RequestSave()
        {
            saveTimer.Stop();
            saveTimer.Interval=400;saveTimer.Start();
        }

        public static void ApplyStyle()
        {
            foreach (FrameForm frame in frames) frame.ApplyStyle();
            if (Home != null) Home.ReadStyle();
            RequestSave();
        }

        public static void ApplyTopmost()
        {
            if (Home != null) Home.TopMost = Config.Topmost;
            foreach (FrameForm frame in frames) { frame.TopMost = Config.Topmost; DesktopView.Pin(frame, !Config.Topmost); }
            RequestSave();
        }

        public static void CreateFrame(string name)
        {
            
            if (name == null) return;
            name = name.Trim().Replace("\r", "").Replace("\n", "");
            if (name.Length == 0) return;
            if (name.Length > 16) name = name.Substring(0, 16);
            FrameModel model = new FrameModel();
            model.Id = Guid.NewGuid().ToString("N");
            model.Name = name;
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            int n = frames.Count;
            model.X = area.Left + 28 + (n % 6) * 26;
            model.Y = area.Top + 28 + (n % 6) * 26;
            for(int y=area.Top+48;y+160<area.Bottom;y+=184){
                for(int x=area.Right-370;x>=area.Left;x-=346){
                    Rectangle candidate=new Rectangle(x-8,y-8,340,178);
                    if(!Home.Bounds.IntersectsWith(candidate)&&!frames.Any(f=>f.Bounds.IntersectsWith(candidate))){
                        model.X=x;model.Y=y;break;
                    }
                }
                if(model.Y==y)break;
            }
            Config.Frames.Add(model);
            SaveSettings();
            FrameForm form = Open(model, true);
            form.BringToFront();
        }

        static FrameForm Open(FrameModel model, bool created)
        {
            FrameForm form = new FrameForm(model);
            frames.Add(form);
            form.FormClosed += delegate { frames.Remove(form); };
            form.Show();
            if (!Config.Topmost) DesktopView.Pin(form, true);
            if (created) form.Activate();
            return form;
        }

        public static void ReloadFrames(){foreach(FrameForm frame in frames.ToArray())frame.Reload();}
        // Put dropped entries into a frame. Returns how many could not be taken in.
        public static int Collect(FrameModel frame, string[] paths)
        {
            int failed=0;
            foreach(string path in paths){
                try{
                    string file=Path.GetFullPath(path).TrimEnd('\\');
                    Desk.Assign(frame,Desk.Holds(file)?file:Files.MoveToDesktop(file));
                }catch(Exception ex){failed++;System.Diagnostics.Debug.WriteLine(ex);}
            }
            RequestSave();
            Desk.Settle();
            return failed;
        }
        public static void Release(Form owner,string path)
        {
            try{
                if(Desk.Holds(path)){Desk.Unassign(path);Desk.Reveal(new List<string>{path});}
                else Files.MoveToDesktop(path);
            }catch(Exception ex){MessageBox.Show(owner,ex.Message,"桌面分区");}
            RequestSave();
            Desk.Settle();
        }
        public static void Dissolve(FrameModel frame)
        {
            foreach(string path in Desk.Leftovers(frame))Files.MoveToDesktop(path);
            List<string> back=frame.Items.Select(Desk.Full).ToList();
            back.ForEach(Desk.Unassign);
            Config.Frames.Remove(frame);
            SaveSettings();
            Desk.Reveal(back);
        }

        public static void Tick(){DesktopView.Follow(frames);Desk.Tick();}
        public static void FollowDesktop(){DesktopView.Follow(frames);}
        public static void RefreshHome(){if(Home!=null&&!Home.IsDisposed)Home.Invalidate();}
        public static void ShowAll()
        {
            foreach(FrameForm frame in frames){
                frame.Show();
                frame.BringToFront();
            }
            if(Home==null)return;
            Home.ReadStyle();
            Home.WindowState=FormWindowState.Normal;
            Home.Show();
            Home.BringToFront();
            Home.Activate();
        }
        public static void HideHomeToTray()
        {
            Home.Hide();
            if (!told)
            {
                told = true;
                Config.ToldTray = true;
                SaveSettings();
                tray.ShowBalloonTip(1800, "桌面分区", "还在右下角。右键可以新建框。", ToolTipIcon.Info);
            }
        }

        public static void Exit()
        {
            Exiting = true;
            try { Store.Save(Config); } catch { }
            foreach (FrameForm frame in frames.ToArray()) frame.ForceClose();
            try { Desk.Stop(); } catch { }
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
            }
            Application.Exit();
        }

        static void BuildTray()
        {
            tray = new NotifyIcon();
            tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray.Text = "桌面分区";
            tray.Visible = true;
            ContextMenuStrip menu = MenuSkin.Make(true);
            
            menu.Items.Add("新建分区与设置", null, delegate { ShowAll(); });
            ToolStripMenuItem auto = new ToolStripMenuItem("开机自动启动");
            menu.Opening+=delegate {auto.Checked=Config.Autostart;}; auto.CheckOnClick = true;
            auto.Checked = Startup.IsEnabled();
            auto.Click += delegate { Startup.SetEnabled(auto.Checked); Config.Autostart = auto.Checked; Home.Invalidate(); RequestSave(); };
#if !PORTABLE
            menu.Items.Add(auto);
#else
            auto.Dispose();
#endif
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出", null, delegate { Exit(); });
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { ShowAll(); };
        }
    }

    static class Palette
    {
        public static Color C(string value){return ColorTranslator.FromHtml(value);}
        public static bool Dark {get{return !Files.IsLight(Files.Parse(App.Config.Color,Color.White));}}
        public static Color Paper {get{return C(Dark?"#25313B":"#FFFFFF");}}
        public static Color Text {get{return C(Dark?"#F1F5F8":"#243238");}}
        public static Color Quiet {get{return C(Dark?"#B1C1CB":"#607079");}}
        public static Color Surface {get{return C(Dark?"#34434F":"#F0F4F5");}}
        public static Color Accent {get{return C(Dark?"#83E0CC":"#136F63");}}
        public static Color Red {get{return C(Dark?"#FFACA6":"#B43F39");}}
        public static Color Active {get{return C(Dark?"#354F54":"#E3F3EE");}}
        public static Color Primary {get{return C(Dark?"#187D70":"#157166");}}
        public static void Round(ToolStripDropDown menu){
            menu.HandleCreated+=delegate{FrameForm.SmoothCorners(menu.Handle);};
        }
    }

    sealed class MenuSkin : ToolStripRenderer
    {
        static readonly Font symbols=new Font("Segoe MDL2 Assets",16,GraphicsUnit.Pixel);
        static readonly Font words=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel);
        static string Symbol(string name){
            switch(name){
                case "在文件夹中显示": case "打开文件夹": return "\uE8B7";
                case "重命名": return "\uE70F";
                case "图标对齐": return "\uECA5";
                case "图标大小": return "\uE8E9";
                case "自动适应大小": return "\uE740";
                case "解散分区": return "\uE738";
                case "移回桌面": return "\uE7F4";
                case "打开": return "\uE8A7";
                case "开机自动启动": return "\uE916";
                case "退出": return "\uE7E8";
                default: return name.StartsWith("跟随桌面") ? "\uE7F4" : "\uE713";
            }
        }
        public static ContextMenuStrip Make(bool tray=false){
            var m=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=false,
                MinimumSize=new Size(196,0),Padding=new Padding(5,6,5,6),Renderer=new MenuSkin(),Font=words};
            Palette.Round(m);
            m.ItemAdded+=delegate(object sender,ToolStripItemEventArgs e){
                e.Item.AutoSize=false;
                e.Item.Size=new Size(196,e.Item is ToolStripSeparator?9:37);
                e.Item.Margin=Padding.Empty;
            };
            m.Opening+=delegate {m.BackColor=Palette.Paper;};
            if(!tray)m.Closed+=delegate{if(m.IsHandleCreated)m.BeginInvoke((Action)delegate{m.Dispose();});};
            return m;
        }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Palette.Paper);}
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){}
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){}
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){}
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){}
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
            using(var p=new Pen(Color.FromArgb(35,Palette.Quiet)))e.Graphics.DrawLine(p,12,4,e.Item.Width-12,4);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            var item=(ToolStripMenuItem)e.Item;
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            bool danger=item.Text=="解散分区"||item.Text=="退出";
            int w=item.Width,h=item.Height;
            if(item.Selected||item.Pressed)HomeForm.Box(g,danger?Color.FromArgb(32,Palette.Red):Palette.Active,5,1,w-10,h-2,8);
            Color ink=danger?Palette.Red:Palette.Text;
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
            if(item.Text=="打开文件夹"||item.Text=="在文件夹中显示"){
                using(var p=new Pen(Palette.Quiet,1.4f)){
                    p.LineJoin=LineJoin.Round;
                    g.DrawPolygon(p,new[]{new Point(17,13),new Point(23,13),new Point(25,15),new Point(32,15),new Point(32,25),new Point(17,25)});
                    g.DrawLine(p,17,17,32,17);
                }
            }else if(item.Text=="解散分区"){
                using(var p=new Pen(ink,1.5f)){
                    g.DrawEllipse(p,17,11,15,15);
                    g.DrawLine(p,21,18.5f,28,18.5f);
                }
            }else TextRenderer.DrawText(g,Symbol(item.Text),symbols,new Rectangle(13,0,24,h),danger?ink:Palette.Quiet,flags|TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g,item.Text,words,new Rectangle(45,0,w-78,h),ink,flags);
            if(item.HasDropDownItems||item.Checked)
                TextRenderer.DrawText(g,item.Checked?"\uE73E":"\uE76C",symbols,new Rectangle(w-36,0,24,h),item.Checked?Palette.Accent:Palette.Quiet,flags|TextFormatFlags.HorizontalCenter);
        }
    }

    sealed class FramePrompt : Form
    {
        TextBox field=new TextBox();
        bool remove;
        string name;
        public FramePrompt(string current,bool dissolve){
            name=current;remove=dissolve;
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
            BackColor=Palette.Paper;DoubleBuffered=true;ClientSize=new Size(334,184);
            HandleCreated+=delegate{FrameForm.SmoothCorners(Handle);};
            Text=remove?"解散分区":"重命名分区";
            field.BorderStyle=BorderStyle.None;field.Text=current;field.MaxLength=16;
            field.Font=new Font("Microsoft YaHei UI",15,GraphicsUnit.Pixel);
            field.BackColor=Palette.Surface;field.ForeColor=Palette.Text;
            field.SetBounds(34,68,266,25);
            if(!remove)Controls.Add(field);
            Button cancel=Choice("取消",128,Palette.Surface,Palette.Text,DialogResult.Cancel);
            Button ok=Choice(remove?"解散":"保存",224,remove?Palette.C("#B4403B"):Palette.Primary,Color.White,DialogResult.OK);
            CancelButton=cancel;AcceptButton=remove?cancel:ok;
            field.TextChanged+=delegate{ok.Enabled=field.Text.Trim().Length>0;};
            Shown+=delegate{if(remove)cancel.Focus();else{field.Focus();field.SelectAll();}};
        }
        Button Choice(string text,int x,Color bg,Color fg,DialogResult result){
            Button b=new Button{Text=text,DialogResult=result,BackColor=bg,ForeColor=fg,FlatStyle=FlatStyle.Flat,
                Font=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel),Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;b.SetBounds(x,126,86,36);
            using(var path=FrameForm.RoundPath(b.ClientRectangle,8))b.Region=new Region(path);
            Controls.Add(b);return b;
        }
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var f=new Font("Microsoft YaHei UI",17,FontStyle.Bold,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,Text,f,new Point(21,19),Palette.Text);
            if(!remove)HomeForm.Box(g,Palette.Surface,23,56,288,44,9);
            else using(var f=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,"「"+name+"」里的图标会回到桌面。\n文件一直在桌面文件夹里，不会移动或删除。",f,new Rectangle(22,53,292,69),Palette.Quiet,TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
        }
        public static string Ask(Form owner,string name,bool remove){
            using(var f=new FramePrompt(name,remove)){
                var area=Screen.FromControl(owner).WorkingArea;
                f.Left=Math.Max(area.Left,Math.Min(area.Right-f.Width,owner.Left+(owner.Width-f.Width)/2));
                f.Top=Math.Max(area.Top,Math.Min(area.Bottom-f.Height,owner.Top+(owner.Height-f.Height)/2));
                f.TopMost=owner.TopMost;
                return f.ShowDialog(owner)==DialogResult.OK?f.field.Text.Trim():null;
            }
        }
        public static string AskFileName(Form owner,string current,bool isFolder){
            using(var f=new FramePrompt(current,false)){
                f.Text=isFolder?"重命名文件夹":"重命名文件";
                f.field.MaxLength=240;
                f.Shown+=delegate{
                    f.field.Focus();
                    int dot=isFolder?-1:current.LastIndexOf('.');
                    if(dot>0)f.field.Select(0,dot);
                    else f.field.SelectAll();
                };
                var area=Screen.FromControl(owner).WorkingArea;
                f.Left=Math.Max(area.Left,Math.Min(area.Right-f.Width,owner.Left+(owner.Width-f.Width)/2));
                f.Top=Math.Max(area.Top,Math.Min(area.Bottom-f.Height,owner.Top+(owner.Height-f.Height)/2));
                f.TopMost=owner.TopMost;
                return f.ShowDialog(owner)==DialogResult.OK?f.field.Text.Trim():null;
            }
        }
    }

    [DataContract]
    sealed class ReleaseInfo
    {
        [DataMember(Name="tag_name")] public string Tag{get;set;}
        [DataMember(Name="body")] public string Body{get;set;}
        [DataMember(Name="html_url")] public string Url{get;set;}
        [DataMember(Name="assets")] public ReleaseAsset[] Assets{get;set;}
    }
    [DataContract]
    sealed class ReleaseAsset
    {
        [DataMember(Name="name")] public string Name{get;set;}
        [DataMember(Name="browser_download_url")] public string Url{get;set;}
    }

    static class Updater
    {
        const string ApiUrl="https://api.github.com/repos/billowssun/DeskPartitions/releases/latest";
        const string TrustedPrefix="https://github.com/billowssun/DeskPartitions/";
        static ReleaseInfo latest;
        static Version latestVer;
        static bool busy;
        public static bool Busy{get{return busy;}}
        public static bool HasUpdate{get{return latest!=null&&latestVer!=null&&latestVer>Current();}}
        public static string Status="当前 v"+CurrentText();
        public static string Action{get{return busy?"":(HasUpdate?"立即更新":"检查更新");}}

        public static Version Current(){return System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;}
        public static string CurrentText(){Version v=Current();return v.Major+"."+v.Minor+"."+v.Build;}

        static void Post(Control ui,Action work){
            if(ui!=null&&!ui.IsDisposed&&ui.IsHandleCreated)ui.BeginInvoke(work);
            else work();
        }
        static System.Net.HttpWebRequest OpenGet(string url){
            System.Net.ServicePointManager.SecurityProtocol|=(System.Net.SecurityProtocolType)3072;
            var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            req.UserAgent="DeskPartitions/"+CurrentText();
            req.Accept="application/vnd.github+json";
            req.Timeout=12000;
            req.ReadWriteTimeout=20000;
            return req;
        }
        static bool Trusted(string url){return url!=null&&url.StartsWith(TrustedPrefix,StringComparison.OrdinalIgnoreCase);}
        static Version ParseVersion(string tag){
            if(string.IsNullOrWhiteSpace(tag))return null;
            string s=tag.Trim();
            if(s.StartsWith("v",StringComparison.OrdinalIgnoreCase))s=s.Substring(1);
            Version v;
            return Version.TryParse(s,out v)?v:null;
        }
        static string Sha256(string path){
            using(var sha=System.Security.Cryptography.SHA256.Create())
            using(var fs=File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-","").ToLowerInvariant();
        }
        static void Download(string url,string target){
            if(!Trusted(url))throw new IOException("下载地址不受信任");
            using(var resp=OpenGet(url).GetResponse())
            using(var src=resp.GetResponseStream())
            using(var dst=File.Create(target)){
                byte[] buf=new byte[65536];
                int n;
                while((n=src.Read(buf,0,buf.Length))>0)dst.Write(buf,0,n);
            }
        }
        static string ReadText(string url){
            if(!Trusted(url))throw new IOException("校验地址不受信任");
            using(var resp=OpenGet(url).GetResponse())
            using(var reader=new StreamReader(resp.GetResponseStream(),System.Text.Encoding.UTF8))
                return reader.ReadToEnd();
        }
        static string ExpectedHash(string sumsText,string fileName){
            foreach(string raw in sumsText.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                string[] parts=raw.Trim().Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length>=2&&string.Equals(parts[1].TrimStart('*'),fileName,StringComparison.OrdinalIgnoreCase))
                    return parts[0].ToLowerInvariant();
            }
            return null;
        }

        public static void Click(Form owner){
            if(busy)return;
            if(HasUpdate)Install(owner);
            else Check(owner);
        }

        public static void Check(Form owner){
            if(busy)return;
            busy=true;
            Status="正在检查更新…";
            App.RefreshHome();
            ThreadPool.QueueUserWorkItem(delegate{
                string nextStatus="检查失败，请稍后重试";
                ReleaseInfo found=null;
                Version foundVer=null;
                try{
                    using(var resp=OpenGet(ApiUrl).GetResponse())
                    using(var stream=resp.GetResponseStream()){
                        var ser=new DataContractJsonSerializer(typeof(ReleaseInfo));
                        found=(ReleaseInfo)ser.ReadObject(stream);
                    }
                    foundVer=found!=null?ParseVersion(found.Tag):null;
                    if(foundVer==null)throw new IOException("版本号无法识别");
                    if(foundVer>Current())nextStatus="发现新版本 v"+foundVer.Major+"."+foundVer.Minor+"."+foundVer.Build;
                    else{nextStatus="已是最新 v"+CurrentText();found=null;foundVer=null;}
                }catch(Exception ex){
                    System.Diagnostics.Debug.WriteLine(ex);
                }
                Post(owner,delegate{
                    latest=found;
                    latestVer=foundVer;
                    Status=nextStatus;
                    busy=false;
                    App.RefreshHome();
                });
            });
        }

        static void Install(Form owner){
            if(latest==null||latestVer==null||latest.Assets==null)return;
            string ver=latestVer.Major+"."+latestVer.Minor+"."+latestVer.Build;
#if PORTABLE
            string assetName="DeskPartitions-v"+ver+"-Portable.zip";
#else
            string assetName="DeskPartitions-v"+ver+"-Setup.exe";
#endif
            ReleaseAsset pkg=latest.Assets.FirstOrDefault(a=>string.Equals(a.Name,assetName,StringComparison.OrdinalIgnoreCase));
            ReleaseAsset sums=latest.Assets.FirstOrDefault(a=>string.Equals(a.Name,"SHA256SUMS.txt",StringComparison.OrdinalIgnoreCase));
            if(pkg==null||!Trusted(pkg.Url)){
                if(latest.Url!=null&&Trusted(latest.Url))Files.Open(owner,latest.Url);
                return;
            }
            string notes=(latest.Body??"").Trim();
            if(notes.Length>420)notes=notes.Substring(0,420)+"…";
            string msg="发现新版本 v"+ver+"（当前 v"+CurrentText()+"）。\n\n"+(notes.Length>0?notes+"\n\n":"")+"是否下载并立即更新？";
            if(MessageBox.Show(owner,msg,"桌面分区更新",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;

            busy=true;
            Status="正在下载 v"+ver+"…";
            App.RefreshHome();
            string tempFile=Path.Combine(Path.GetTempPath(),assetName);
            string exePath=Application.ExecutablePath;
            int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
            ThreadPool.QueueUserWorkItem(delegate{
                string error=null;
                string scriptPath=Path.Combine(Path.GetTempPath(),"dp-upd-"+pid+".ps1");
                try{
                    Download(pkg.Url,tempFile);
                    if(sums!=null&&Trusted(sums.Url)){
                        string want=ExpectedHash(ReadText(sums.Url),assetName);
                        if(want==null||!string.Equals(Sha256(tempFile),want,StringComparison.OrdinalIgnoreCase))
                            throw new IOException("安装包校验失败");
                    }
                    string safeTemp=tempFile.Replace("'","''");
                    string safeExe=exePath.Replace("'","''");
                    string safeScript=scriptPath.Replace("'","''");
#if PORTABLE
                    string tempDir=Path.Combine(Path.GetTempPath(),"dp-upd-"+pid).Replace("'","''");
                    string script="Wait-Process -Id "+pid+" -Timeout 10 -ErrorAction SilentlyContinue\r\n"
                        +"Remove-Item -LiteralPath '"+tempDir+"' -Recurse -Force -ErrorAction SilentlyContinue\r\n"
                        +"Expand-Archive -LiteralPath '"+safeTemp+"' -DestinationPath '"+tempDir+"' -Force\r\n"
                        +"Copy-Item -LiteralPath '"+tempDir+"\\DeskPartitions-Portable.exe' -Destination '"+safeExe+"' -Force\r\n"
                        +"Remove-Item -LiteralPath '"+tempDir+"' -Recurse -Force -ErrorAction SilentlyContinue\r\n"
                        +"Remove-Item -LiteralPath '"+safeTemp+"' -Force -ErrorAction SilentlyContinue\r\n"
                        +"Start-Process explorer.exe -ArgumentList ('\"' + '"+safeExe+"' + '\"')\r\n"
                        +"Remove-Item -LiteralPath '"+safeScript+"' -Force -ErrorAction SilentlyContinue\r\n";
#else
                    string script="Wait-Process -Id "+pid+" -Timeout 10 -ErrorAction SilentlyContinue\r\n"
                        +"$p = Start-Process -FilePath '"+safeTemp+"' -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -Wait -PassThru\r\n"
                        +"Remove-Item -LiteralPath '"+safeTemp+"' -Force -ErrorAction SilentlyContinue\r\n"
                        +"if ($p.ExitCode -eq 0) { Start-Process explorer.exe -ArgumentList ('\"' + '"+safeExe+"' + '\"') }\r\n"
                        +"Remove-Item -LiteralPath '"+safeScript+"' -Force -ErrorAction SilentlyContinue\r\n";
#endif
                    File.WriteAllText(scriptPath,script,new System.Text.UTF8Encoding(true));
                    var psi=new System.Diagnostics.ProcessStartInfo("powershell.exe","-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \""+scriptPath+"\""){
                        CreateNoWindow=true,
                        UseShellExecute=false
                    };
                    System.Diagnostics.Process.Start(psi);
                }catch(Exception ex){
                    error=ex.Message;
                    try{if(File.Exists(tempFile))File.Delete(tempFile);}catch{}
                    try{if(File.Exists(scriptPath))File.Delete(scriptPath);}catch{}
                }
                Post(owner,delegate{
                    busy=false;
                    if(error!=null){
                        Status="更新失败："+error;
                        App.RefreshHome();
                        MessageBox.Show(owner,"更新失败："+error,"桌面分区",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    }else{
                        App.Exit();
                    }
                });
            });
        }
    }

    class HomeForm : Form
    {
        static Color ink=Color.FromArgb(30,42,47), muted=Color.FromArgb(95,108,114), teal=Color.FromArgb(21,113,102);
        string[] colors={"#F4F1EA","#E1F1EA","#DEEAFB","#ECE5FA","#FBE3DA","#26343F"};
        sealed class HintBox : TextBox
        {
            protected override void WndProc(ref Message m){
                base.WndProc(ref m);
                if((m.Msg==15||m.Msg==0x318)&&TextLength==0){
                    using(var g=m.Msg==15?Graphics.FromHwnd(Handle):Graphics.FromHdc(m.WParam))
                        TextRenderer.DrawText(g,"输入项目名",Font,ClientRectangle,Palette.Quiet,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
                }
            }
        }
        TextBox input=new HintBox();
        bool sliding;
        int hover=-1;
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hwnd,int msg,int w,string text);
        public HomeForm(){
            FormBorderStyle=FormBorderStyle.None;
            Text="桌面分区";
            StartPosition=FormStartPosition.CenterScreen;
            DoubleBuffered=true;
            BackColor=Palette.Paper;
            ClientSize=new Size(376,456);
            HandleCreated+=delegate {FrameForm.SmoothCorners(Handle);};
            input.BorderStyle=BorderStyle.None;
            input.BackColor=C("#F3F6F6");
            input.ForeColor=ink;
            input.Font=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel);
            input.MaxLength=16;
            input.SetBounds(40,100,184,24);
            Controls.Add(input);
            ReadStyle();
            input.AccessibleName="项目名称";
            input.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Create();}};
            KeyPreview=true;
            KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape)Close();};
        }
        void Create(){
            int index=1;
            while(App.Config.Frames.Any(f=>f.Name=="新分区 "+index))index++;
            App.CreateFrame(input.Text.Trim().Length==0?"新分区 "+index:input.Text);
            input.Clear();
            Invalidate();
        }
        public void ReadStyle(){
            ink=Palette.Text; muted=Palette.Quiet; teal=Palette.Primary;
            BackColor=Palette.Paper;input.BackColor=Palette.Surface;input.ForeColor=ink;
            Invalidate();
        }
        static Color C(string hex){return Files.Parse(hex,Color.White);}
        public static void Box(Graphics g,Color color,int x,int y,int w,int h,int r){
            using(var b=new SolidBrush(color))
            using(var path=FrameForm.RoundPath(new Rectangle(x,y,w,h),r))g.FillPath(b,path);
        }
        static void T(Graphics g,string text,int x,int y,int size,Color color,bool bold=false){
            using(var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,text,f,new Point(x,y),color,TextFormatFlags.NoPadding);
        }
        void Toggle(Graphics g,int y,bool on){
            Box(g,on?teal:C(Palette.Dark?"#536471":"#CFD7D9"),310,y,38,22,11);
            Box(g,Color.White,on?329:313,y+3,16,16,8);
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            var cfg=App.Config;
            
            Box(g,teal,28,27,36,36,10);
            Box(g,Color.White,36,36,8,18,3);
            Box(g,C("#A7E4CF"),47,36,9,7,2);
            Box(g,Color.White,47,46,9,8,2);
            T(g,"桌面分区",76,30,21,ink,true);
            T(g,cfg.Frames.Count+" 个分区",178,38,12,muted);
            if(hover==1)Box(g,Palette.Surface,320,27,32,32,10);
            using(var pen=new Pen(muted,1.6f)){g.DrawLine(pen,331,38,341,48);g.DrawLine(pen,341,38,331,48);}
            Box(g,Palette.Surface,28,87,210,46,12);
            Box(g,hover==2?C("#10594F"):teal,248,87,100,46,12);
            T(g,"＋ 新建分区",255,99,15,Color.White,true);
            T(g,"分区背景",28,164,14,ink,true);
            for(int i=0;i<7;i++){
                int x=32+i*47;
                if(i==6){
                    using(var brush=new LinearGradientBrush(new Point(x,197),new Point(x+26,223),C("#F7AD88"),C("#8487DA"))){
                        brush.InterpolationColors=new ColorBlend{Colors=new[]{C("#F7AD88"),C("#95DFCC"),C("#8487DA")},Positions=new[]{0f,.5f,1f}};
                        g.FillEllipse(brush,x,197,28,28);
                    }
                    using(var pen=new Pen(ink,1.6f)){g.DrawLine(pen,x+8,211,x+20,211);g.DrawLine(pen,x+14,205,x+14,217);}
                }else Box(g,C(colors[i]),x,197,28,28,14);
                if(i==Array.IndexOf(colors,cfg.Color) || (i==6&&!colors.Contains(cfg.Color)) || hover==10+i)
                    using(var pen=new Pen(hover==10+i?muted:Palette.Accent,1.8f))g.DrawEllipse(pen,x-4,193,36,36);
            }
            T(g,"不透明度",28,251,14,muted);
            Box(g,Palette.Surface,108,259,182,5,2);
            int v=(cfg.Opacity-60)*182/40;
            if(v>0)Box(g,Palette.Accent,108,259,v,5,2);
            Box(g,Palette.Accent,100+v,253,17,17,8);
            T(g,cfg.Opacity+"%",308,251,14,ink);
            Box(g,Color.FromArgb(65,muted),28,297,320,1,1);
            T(g,"固定在最前",28,319,14,ink);
#if PORTABLE
            T(g,"绿色版  ·  设置保存在程序旁的 Data 目录",28,363,13,muted);
            Toggle(g,318,cfg.Topmost);
#else
            T(g,"开机自动启动",28,363,14,ink);
            Toggle(g,318,cfg.Topmost);Toggle(g,362,cfg.Autostart);
#endif
            Box(g,Color.FromArgb(45,muted),28,404,320,1,1);
            using(var f=new Font("Microsoft YaHei UI",12,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,Updater.Status,f,new Rectangle(28,414,218,24),Updater.HasUpdate?teal:muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
            string action=Updater.Action;
            if(action.Length>0){
                using(var f=new Font("Microsoft YaHei UI",12,Updater.HasUpdate?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g,action,f,new Rectangle(248,414,100,24),hover==6?Palette.Accent:teal,TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            }
        }
        int Hit(int x,int y){
            if(x>=320&&x<=352&&y>=27&&y<=59)return 1;
            if(y>=87&&y<=133&&x>=248&&x<=348)return 2;
            if(y>=191&&y<=231&&x>=26&&x<=348)return 10+(x-26)/47;
            if(y>=245&&y<=278&&x>=98&&x<=300)return 3;
            if(x>=28&&x<=348&&y>=312&&y<=346)return 4;
#if !PORTABLE
            if(x>=28&&x<=348&&y>=356&&y<=390)return 5;
#endif
            if(!Updater.Busy&&x>=248&&x<=348&&y>=410&&y<=444)return 6;
            return -1;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            int h=Hit(e.X,e.Y);
            if(h!=hover){hover=h;Cursor=h<0?Cursors.Default:Cursors.Hand;Invalidate();}
            if(sliding){App.Config.Opacity=60+Math.Min(40,Math.Max(0,(int)Math.Round((e.X-108)*40.0/182)));App.ApplyStyle();}
        }
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)sliding=false;base.OnMouseCaptureChanged(e);}
        protected override void OnMouseUp(MouseEventArgs e){sliding=false;Capture=false;}
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            int h=Hit(e.X,e.Y);
            var cfg=App.Config;
            if(h==1)Close();
            else if(h==2)Create();
            else if(h==3){sliding=true;Capture=true;OnMouseMove(e);}
            else if(h==4){cfg.Topmost=!cfg.Topmost;App.ApplyTopmost();}
            else if(h==5){Startup.SetEnabled(!cfg.Autostart);cfg.Autostart=Startup.IsEnabled();App.RequestSave();}
            else if(h==6){Updater.Click(this);}
            else if(h==16){
                using(var d=new ColorDialog{FullOpen=true,Color=C(cfg.Color)})
                    if(d.ShowDialog(this)==DialogResult.OK){cfg.Color=Files.ToHex(d.Color);App.ApplyStyle();}
            }else if(h>=10){cfg.Color=colors[h-10];App.ApplyStyle();}
            else if(e.Y<80)NativeRelease.Drag(Handle);
            else if(e.Y<134)input.Focus();
            Invalidate();
        }
        protected override void OnFormClosing(FormClosingEventArgs e){
            if(!App.Exiting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;App.HideHomeToTray();}
        }
    }

    class DropHint : Label
    {
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int x=Width/2;
            using(var path=FrameForm.RoundPath(new Rectangle(13,6,Width-27,Height-20),11))
            using(var pen=new Pen(Color.FromArgb(88,ForeColor),1.2f)){
                pen.DashPattern=new float[]{4,4};g.DrawPath(pen,path);
            }
            using(var pen=new Pen(ForeColor,1.6f)){
                g.DrawLine(pen,x,24,x,38);
                g.DrawLines(pen,new[]{new Point(x-6,32),new Point(x,38),new Point(x+6,32)});
                g.DrawLines(pen,new[]{new Point(x-10,38),new Point(x-10,43),new Point(x+10,43),new Point(x+10,38)});
            }
            TextRenderer.DrawText(g,"拖入文件或文件夹",Font,new Rectangle(0,49,Width,26),ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
    }
    sealed class AlignmentPicker : Control
    {
        const int Cell=40;
        readonly int selected;
        int hover=-1;
        static readonly string[] Names={"左上","上方居中","右上","左侧居中","正中","右侧居中","左下","下方居中","右下"};
        public event Action<int> Selected;
        public AlignmentPicker(int value)
        {
            selected=value;
            Size=new Size(132,160);
            BackColor=Palette.Paper;
            DoubleBuffered=true;
            Cursor=Cursors.Hand;
            AccessibleName="图标对齐";
        }
        int Hit(Point p)
        {
            if(!new Rectangle(6,6,120,120).Contains(p))return -1;
            return (p.Y-6)/Cell*3+(p.X-6)/Cell;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int next=Hit(e.Location);
            if(next!=hover){hover=next;Invalidate();}
        }
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i=Hit(e.Location);
            if(i>=0 && e.Button==MouseButtons.Left && Selected!=null)Selected(i);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Color accent=Palette.Accent;
            for(int i=0;i<9;i++){
                int x=8+i%3*Cell,y=8+i/3*Cell;
                Color bg=i==selected?Palette.Primary:i==hover?Palette.Active:Palette.Surface;
                HomeForm.Box(g,bg,x,y,36,36,8);
                Color dot=i==selected?Color.White:accent;
                for(int j=0;j<4;j++)
                    HomeForm.Box(g,dot,x+5+i%3*6+(j%2)*8,y+5+i/3*6+(j/2)*8,6,6,2);
            }
            int shown=hover>=0?hover:selected;
            if(shown>=0&&shown<9)TextRenderer.DrawText(g,Names[shown],Font,new Rectangle(0,128,Width,26),accent,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
    }

    sealed class TileViewport : Panel
    {
        public const int Rail=12;
        public int Offset { get; private set; }
        int limit, grab, remainder;
        bool hover, dragging;
        public TileViewport(){
            DoubleBuffered=true;
            ResizeRedraw=true;
            AutoScroll=false;
        }
        public void SetRange(int content,int viewport){
            limit=Math.Max(0,content-viewport);
            Offset=Math.Min(limit,Offset);
            if(limit==0){Capture=false;hover=false;Cursor=Cursors.Default;remainder=0;}
            Invalidate();
        }
        int Track {get{return Math.Max(1,Height-6);}}
        int Thumb {get{return Math.Min(Track,Math.Max(24,(int)Math.Round(Track*(double)Height/Math.Max(1,Height+limit))));}}
        int ThumbY {get{return 3+(int)Math.Round((Track-Thumb)*(double)Offset/Math.Max(1,limit));}}
        bool Over(Point p){return limit>0&&p.X>=Width-Rail&&ClientRectangle.Contains(p);}
        void MoveTo(int value){
            int target=Math.Max(0,Math.Min(limit,value));
            if(target==Offset)return;
            int delta=Offset-target;
            Offset=target;
            SuspendLayout();
            foreach(Control tile in Controls)tile.Top+=delta;
            ResumeLayout(false);
            Invalidate();
        }
        public bool Wheel(MouseEventArgs e){
            if(limit<=0)return false;
            remainder+=e.Delta*52;
            MoveTo(Offset-remainder/120);
            remainder%=120;
            var handled=e as HandledMouseEventArgs;
            if(handled!=null)handled.Handled=true;
            return true;
        }
        protected override void OnMouseWheel(MouseEventArgs e){
            if(!Wheel(e))base.OnMouseWheel(e);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            bool next=Over(e.Location);
            if(hover!=next){hover=next;Invalidate();}
            Cursor=dragging||hover?Cursors.Hand:Cursors.Default;
            if(dragging)MoveTo((int)Math.Round((e.Y-3-grab)*(double)limit/Math.Max(1,Track-Thumb)));
            base.OnMouseMove(e);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left||!Over(e.Location))return;
            if(e.Y<ThumbY||e.Y>=ThumbY+Thumb){
                MoveTo(Offset+(e.Y<ThumbY?-1:1)*Math.Max(52,Height-24));
                return;
            }
            grab=e.Y-ThumbY;dragging=true;Capture=true;Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e){
            if(dragging)Capture=false;
            base.OnMouseUp(e);
        }
        protected override void OnMouseCaptureChanged(EventArgs e){
            if(!Capture){dragging=false;Invalidate();}
            base.OnMouseCaptureChanged(e);
        }
        protected override void OnMouseLeave(EventArgs e){
            hover=false;Invalidate();base.OnMouseLeave(e);
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            if(limit<=0)return;
            int width=hover||dragging?6:4;
            Color tint=Files.IsLight(BackColor)?Color.FromArgb(19,36,45):Color.White;
            int alpha=dragging?205:hover?155:86;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            HomeForm.Box(e.Graphics,Color.FromArgb(alpha,tint),Width-(Rail+width)/2,ThumbY,width,Thumb,width/2);
        }
    }

    sealed class MenuDots : Button
    {
        public MenuDots(){
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            FlatAppearance.BorderColor = Color.FromArgb(0, 255, 255, 255);
            FlatAppearance.MouseDownBackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }
        protected override bool ShowFocusCues { get { return false; } }
        protected override void OnMouseEnter(EventArgs e) { Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e){
            using(var bg=new SolidBrush(BackColor))e.Graphics.FillRectangle(bg,ClientRectangle);
            if(ClientRectangle.Contains(PointToClient(Cursor.Position))){
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                HomeForm.Box(e.Graphics,FlatAppearance.MouseOverBackColor,1,1,Width-2,Height-2,6);
            }
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var b=new SolidBrush(ForeColor))for(int i=0;i<3;i++)e.Graphics.FillEllipse(b,6+i*6,12,3,3);
        }
    }

    class FrameForm : Form
    {
        FrameModel model;
        Panel header;
        Label title;
        Label countLabel;
        TileViewport flow;
        Label empty;
        bool dead;
        bool hot;
        bool loaded;

        public FrameForm(FrameModel model)
        {
            this.model = model;
            HandleCreated+=delegate {SmoothCorners(Handle);};
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            AllowDrop = true;
            DoubleBuffered = true;
            Font = new Font("Microsoft YaHei UI", 9f);
            Location = new Point(model.X, model.Y);
            MinimumSize=new Size(136,122); Padding=new Padding(7); ClientSize = new Size(320, 180);

            header = new Panel(); header.Cursor=Cursors.Default;
            header.Dock = DockStyle.Top;
            header.Height = 30;
            header.MouseDown += BeginDrag;
            Controls.Add(header);

            title = new Label();
            title.AutoSize = false;
            title.Font = new Font("Microsoft YaHei UI", 14f, FontStyle.Bold,GraphicsUnit.Pixel);
            title.SetBounds(18, 5, 180, 22); title.AutoEllipsis=true; title.UseMnemonic=false; header.Paint+=delegate(object sender,PaintEventArgs e){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias; HomeForm.Box(e.Graphics,Files.IsLight(BackColor)?Color.FromArgb(21,113,102):Color.FromArgb(113,222,200),6,11,8,8,4);};
            title.Text = model.Name;
            title.MouseDown += BeginDrag;
            header.Controls.Add(title);

            countLabel = new Label();
            countLabel.AutoSize = false;
            countLabel.Font = new Font("Microsoft YaHei UI", 13f,GraphicsUnit.Pixel);
            countLabel.SetBounds(200, 5, 32, 20);
            countLabel.TextAlign = ContentAlignment.MiddleRight;
            header.Controls.Add(countLabel);

            Button menu = new MenuDots();
            menu.Text = "";
            menu.SetBounds(258, 2, 26, 26);
            menu.FlatStyle = FlatStyle.Flat;
            menu.FlatAppearance.BorderSize = 0;
            menu.Cursor = Cursors.Hand;
            menu.Click += delegate { ShowMenu(menu); };
            header.Controls.Add(menu);

            flow = new TileViewport(); flow.Cursor=Cursors.Default;
            flow.Dock = DockStyle.Fill;
            
            
            
            flow.AllowDrop = true;
            flow.DragEnter += OnDragEnter;
            flow.DragOver += OnDragOver;
            flow.DragLeave += OnDragLeave;
            flow.DragDrop += OnDragDrop;
            Controls.Add(flow);
            flow.BringToFront();

            empty = new DropHint(); empty.Cursor=Cursors.Default;
            empty.Text = "";
            empty.Dock = DockStyle.Fill;
            empty.TextAlign = ContentAlignment.MiddleCenter;
            empty.Font = new Font("Microsoft YaHei UI", 14f,GraphicsUnit.Pixel);
            Controls.Add(empty); empty.BringToFront(); empty.AllowDrop=true; empty.DragEnter+=OnDragEnter; empty.DragDrop+=OnDragDrop; empty.DragLeave+=OnDragLeave;

            DragEnter += OnDragEnter;
            DragOver += OnDragOver;
            DragLeave += OnDragLeave;
            DragDrop += OnDragDrop;

            foreach(Control c in new Control[]{this,header,title,countLabel,empty,flow})
                c.MouseUp+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Right)ShowMenu(null);};
            countLabel.MouseDown+=BeginDrag;
            Text=model.Name;

            ApplyStyle();
            Reload();
            loaded = true;
            KeepOnScreen();
        }

        public void ApplyStyle()
        {
            Color bg = Files.Parse(App.Config.Color, Color.FromArgb(244, 241, 234));
            bool light = Files.IsLight(bg);
            Color ink = light ? Color.FromArgb(36, 33, 29) : Color.FromArgb(250, 252, 255);
            Color mute = light ? Color.FromArgb(120, 113, 104) : Color.FromArgb(188, 205, 218);
            Color head = bg; flow.ForeColor=ink;
            BackColor = bg;
            Opacity = Math.Max(0.6, Math.Min(1.0, App.Config.Opacity / 100.0));
            header.BackColor = head;
            title.ForeColor = ink;
            title.BackColor = head;
            countLabel.ForeColor = mute;
            countLabel.BackColor = head;
            flow.BackColor = bg;
            empty.ForeColor = mute;
            empty.BackColor = bg;
            TopMost = App.Config.Topmost;
            foreach (Control control in header.Controls)
            {
                Button button = control as Button;
                if (button != null)
                {
                    button.BackColor = head;
                    button.FlatAppearance.MouseOverBackColor=Files.Shift(head,light?-10:12);
                    button.ForeColor = mute;
                }
            }
            Invalidate();
        }

        public void ForceClose()
        {
            dead = true;
            Close();
        }

        void ShowMenu(Control anchor)
        {
            ContextMenuStrip menu = MenuSkin.Make();
            menu.Items.Add("打开文件夹",null,delegate {Files.ShowInFolder(this,Desk.Paths(model));});
            menu.Items.Add("重命名",null,delegate { Rename(); });
            menu.Items.Add(new ToolStripSeparator());
            var align=new ToolStripMenuItem("图标对齐");
            var grid=new AlignmentPicker(model.Alignment);
            grid.Selected+=delegate(int choice){
                model.Alignment=choice;
                ArrangeTiles();
                App.RequestSave();
                menu.Close();
            };
            var popup=new ToolStripDropDownMenu {ShowImageMargin=false,ShowCheckMargin=false,Padding=Padding.Empty};
            Palette.Round(popup);popup.Renderer=new MenuSkin(); align.DropDown=popup;
            align.DropDownItems.Add(new ToolStripControlHost(grid){AutoSize=false,Size=grid.Size,Margin=Padding.Empty,Padding=Padding.Empty});
            
            menu.Items.Add(align);
            var sizeMenu = new ToolStripMenuItem("图标大小");
            var sizePopup = new ToolStripDropDownMenu { ShowImageMargin = false, ShowCheckMargin = false, Padding = Padding.Empty };
            Palette.Round(sizePopup); sizePopup.Renderer = new MenuSkin(); sizeMenu.DropDown = sizePopup;
            int deskSize = Files.DesktopIconSize();
            int currentSize = model.IconSize;
            var autoItem = new ToolStripMenuItem("跟随桌面 (" + deskSize + ")");
            autoItem.Checked = (currentSize <= 0);
            autoItem.Click += delegate {
                model.IconSize = 0;
                model.ManualWidth = 0;
                model.ManualHeight = 0;
                App.RequestSave();
                shown = null;
                Reload();
            };
            sizePopup.Items.Add(autoItem);
            sizePopup.Items.Add(new ToolStripSeparator());
            int[] sizes = new int[] { 32, 48, 64, 80 };
            string[] labels = new string[] { "小 (32)", "中 (48)", "大 (64)", "特大 (80)" };
            for (int i = 0; i < sizes.Length; i++) {
                int s = sizes[i];
                var item = new ToolStripMenuItem(labels[i]);
                item.Checked = (currentSize == s);
                item.Click += delegate {
                    model.IconSize = s;
                    model.ManualWidth = 0;
                    model.ManualHeight = 0;
                    App.RequestSave();
                    shown = null;
                    Reload();
                };
                sizePopup.Items.Add(item);
            }
            menu.Items.Add(sizeMenu);
            var fit = new ToolStripMenuItem("自动适应大小");
            fit.Checked = model.ManualWidth == 0;
            fit.Click += delegate {
                if(model.ManualWidth==0){
                    model.ManualWidth=Width;
                    model.ManualHeight=Height;
                }else model.ManualWidth = model.ManualHeight = 0;
                Fit(flow.Controls.Count);
                SaveGeometry();
            };
            menu.Items.Add(fit);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("新建分区与设置",null,delegate {App.ShowAll();});
            menu.Items.Add("解散分区", null, delegate { Dissolve(); });
            if(anchor==null)menu.Show(Cursor.Position);
            else menu.Show(anchor,new Point(anchor.Width,anchor.Height+4),ToolStripDropDownDirection.BelowLeft);
        }

        void Rename()
        {
            string name = FramePrompt.Ask(this,model.Name,false);
            if (name == null) return;
            name = name.Trim().Replace("\r", "").Replace("\n", "");
            if (name.Length == 0) return;
            if (name.Length > 16) name = name.Substring(0, 16);
            model.Name = name;
            title.Text = name;
            Text = name;
            App.RequestSave();
        }

        void Dissolve()
        {
            if(FramePrompt.Ask(this,model.Name,true)==null)return;
            try{App.Dissolve(model);}
            catch(Exception ex){
                Desk.Settle();
                MessageBox.Show(this,"分区已保留，请检查剩余文件。\n"+ex.Message);
                return;
            }
            dead=true;
            App.Home.Invalidate();
            Close();
        }
        string shown;
        public void Reload()
        {
            if (FileTile.Dragging) return; // the tile in hand has to survive until the drop is done
            List<FileSystemInfo> items = new List<FileSystemInfo>();
            foreach (string path in Desk.Paths(model))
                items.Add(Directory.Exists(path) ? (FileSystemInfo)new DirectoryInfo(path) : new FileInfo(path));
            items.Sort(delegate(FileSystemInfo a, FileSystemInfo b)
            {
                bool ad = a is DirectoryInfo;
                bool bd = b is DirectoryInfo;
                if (ad != bd) return ad ? -1 : 1;
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            });
            string now = string.Join("|", items.Select(i => i.FullName + ":" + (i is FileInfo ? ((FileInfo)i).LastWriteTimeUtc.Ticks.ToString() : "d")));
            if (now == shown) return;
            shown = now;

            flow.SuspendLayout();
            while (flow.Controls.Count > 0)
            {
                Control old = flow.Controls[0];
                flow.Controls.Remove(old);
                old.Dispose();
            }
            foreach (FileSystemInfo item in items)
            {
                flow.Controls.Add(new FileTile(item, this, NormalizeIconSize(model.IconSize)));
            }
            flow.ResumeLayout(false);
            countLabel.Text = items.Count.ToString();
            empty.Visible = items.Count == 0;
            flow.Visible = items.Count > 0;
            Fit(items.Count);
        }

        public static int NormalizeIconSize(int size)
        {
            if (size <= 0) return Files.DesktopIconSize();
            if (size < 24) return 24;
            if (size > 128) return 128;
            return size;
        }
        static int TileWidthFor(int iconSize) { return (iconSize <= 32 ? 90 : iconSize + 44) + 4; }
        static int TileHeightFor(int iconSize) { return iconSize <= 32 ? 78 : iconSize + 46; }
        const int ChromeHeight = 44;
        void Fit(int count)
        {
            int iconSize = NormalizeIconSize(model.IconSize);
            int tileW = TileWidthFor(iconSize), tileH = TileHeightFor(iconSize);
            int colsAuto = iconSize >= 64 ? 3 : 4;
            int rows = Math.Max(1, (count + colsAuto - 1) / colsAuto);
            int width = Math.Max(194, 18 + Math.Min(colsAuto, count) * tileW);
            int maxRows = iconSize >= 64 ? 3 : 4;
            if (rows > maxRows) width += TileViewport.Rail;
            int height = count == 0 ? 140 : ChromeHeight + Math.Min(maxRows, rows) * tileH + 2;
            if(model.ManualWidth>0 && model.ManualHeight>0){
                width=model.ManualWidth;
                height=model.ManualHeight;
            }
            Rectangle area=Screen.FromControl(this).WorkingArea;
            ClientSize=new Size(Math.Min(width,area.Width-16),Math.Min(height,area.Height-16));
            ArrangeTiles();
            if(loaded) KeepOnScreen();
        }

        void ArrangeTiles()
        {
            int iconSize = NormalizeIconSize(model.IconSize);
            int tileW = TileWidthFor(iconSize), tileH = TileHeightFor(iconSize);
            int w=ClientSize.Width-Padding.Horizontal;
            int n=flow.Controls.Count;
            bool showCount=w>=218;
            countLabel.Visible=showCount;
            countLabel.Left=w-62;
            title.Width=Math.Max(20,w-(showCount?80:46));
            foreach(Button b in header.Controls.OfType<Button>()) b.Left=w-26;
            int cols=Math.Max(1,w/tileW);
            int h=ClientSize.Height-ChromeHeight;
            if(((n+cols-1)/cols)*tileH>h){
                w-=TileViewport.Rail;
                cols=Math.Max(1,w/tileW);
            }
            int rows=(n+cols-1)/cols;
            int alignment=Math.Max(0,Math.Min(8,model.Alignment));
            int y=Math.Max(0,h-rows*tileH)*(alignment/3)/2;
            flow.SuspendLayout();
            flow.SetRange(rows*tileH,h);
            for(int i=0;i<n;i++){
                int row=i/cols;
                int used=Math.Min(cols,n-row*cols);
                int x=(w-used*tileW)*(alignment%3)/2;
                flow.Controls[i].Location=new Point(x+2+(i%cols)*tileW,
                    y+row*tileH-flow.Offset);
            }
            
            flow.ResumeLayout(true);
        }

        protected override void OnMouseWheel(MouseEventArgs e){
            if(flow==null||!flow.Wheel(e))base.OnMouseWheel(e);
        }

        int edge;
        Point mouseStart;
        Rectangle initial;
        int EdgeAt(Point p)
        {
            int x=p.X<7?1:p.X>=Width-7?2:0;
            int y=p.Y<7?4:p.Y>=Height-7?8:0;
            if(x+y==0)return 0;
            if(x==0)x=p.X<20?1:p.X>=Width-20?2:0;
            if(y==0)y=p.Y<20?4:p.Y>=Height-20?8:0;
            return x|y;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left)return;
            edge=EdgeAt(e.Location);
            if(edge==0)return;
            mouseStart=PointToScreen(e.Location);
            initial=Bounds;
            Capture=true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(edge==0){
                int hit=EdgeAt(e.Location);
                Cursor=hit==0?Cursors.Default:hit<4?Cursors.SizeWE:hit==4||hit==8?Cursors.SizeNS:
                    hit==5||hit==10?Cursors.SizeNWSE:Cursors.SizeNESW;
                return;
            }
            Point p=PointToScreen(e.Location);
            int dx=p.X-mouseStart.X, dy=p.Y-mouseStart.Y;
            int l=initial.Left,r=initial.Right,t=initial.Top,b=initial.Bottom;
            if((edge&1)!=0)l=Math.Min(l+dx,r-MinimumSize.Width);
            if((edge&2)!=0)r=Math.Max(r+dx,l+MinimumSize.Width);
            if((edge&4)!=0)t=Math.Min(t+dy,b-MinimumSize.Height);
            if((edge&8)!=0)b=Math.Max(b+dy,t+MinimumSize.Height);
            Bounds=Rectangle.FromLTRB(l,t,r,b);
        }
        void SaveGeometry()
        {
            model.X=Left;
            model.Y=Top;
            App.RequestSave();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if(edge==0||Capture)return;
            edge=0;
            Cursor=Cursors.Default;
            if(Size==initial.Size)return;
            model.ManualWidth=Width;
            model.ManualHeight=Height;
            SaveGeometry();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if(edge!=0)Capture=false;
        }

        void KeepOnScreen()
        {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            int x = Left;
            int y = Top;
            if (x + Width > area.Right) x = area.Right - Width - 8;
            if (y + Height > area.Bottom) y = area.Bottom - Height - 8;
            if (x < area.Left) x = area.Left + 8;
            if (y < area.Top) y = area.Top + 8;
            if (x != Left || y != Top) Location = new Point(x, y);
        }

        void BeginDrag(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            NativeRelease.Drag(Handle);
            KeepOnScreen();
            model.X = Left;
            model.Y = Top;
            App.RequestSave();
        }

        void OnDragEnter(object sender, DragEventArgs e)
        {
            if ((e.AllowedEffect & DragDropEffects.Move)!=0 && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Move;
                hot = true;
                Invalidate();
            }
            DragGhost.Enter(Handle, e);
        }

        void OnDragOver(object sender, DragEventArgs e)
        {
            if ((e.AllowedEffect & DragDropEffects.Move)!=0 && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Move;
            DragGhost.Over(e);
        }

        void OnDragLeave(object sender, EventArgs e)
        {
            Point point = PointToClient(Cursor.Position);
            if (!ClientRectangle.Contains(point))
            {
                hot = false;
                Invalidate();
            }
            DragGhost.Leave();
        }

        void OnDragDrop(object sender, DragEventArgs e)
        {
            DragGhost.Drop(e);
            hot = false;
            Invalidate();
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            bool allowed = (e.AllowedEffect & DragDropEffects.Move) != 0;
            // Never answer "moved": the source would then be free to delete its original, and desktop files stay where they are.
            e.Effect = DragDropEffects.None;
            if (paths == null || !allowed) return;
            int failed = App.Collect(model, paths);
            if (failed > 0) BeginInvoke((Action)delegate { MessageBox.Show(this, failed + " 个文件未能移入，请检查原位置。"); });
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if(!hot)return;
            Color line = Color.FromArgb(69,186,163);
            using (Pen pen = new Pen(line, 2f))
            using (GraphicsPath path = RoundPath(new Rectangle(1, 1, Width - 3, Height - 3), 11))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawPath(pen, path);
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW: keep partition frames out of Alt+Tab
                cp.ExStyle &= ~0x00040000; // clear WS_EX_APPWINDOW
                return cp;
            }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            
            if (flow != null && empty != null) ArrangeTiles();
            Invalidate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!dead && !App.Exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int length);
        public static void SmoothCorners(IntPtr hwnd)
        {
            int round=2, noOutline=-2;
            DwmSetWindowAttribute(hwnd,33,ref round,4);
            DwmSetWindowAttribute(hwnd,34,ref noOutline,4);
        }
        public static GraphicsPath RoundPath(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            if (bounds.Width < d || bounds.Height < d)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    class FileTile : Panel
    {
        public string FullPath;
        Bitmap bitmap;
        bool pressed;
        Point pressAt;
        FrameForm owner;
        int pictureSize;

        public FileTile(FileSystemInfo item, FrameForm owner, int iconSize)
        {
            this.owner = owner;
            FullPath = item.FullName;
            int tileW = iconSize <= 32 ? 90 : iconSize + 44;
            int tileH = iconSize <= 32 ? 78 : iconSize + 46;
            Width = tileW;
            Height = tileH;
            Margin = new Padding(2,0,2,0);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;

            PictureBox picture = new PictureBox();
            picture.SetBounds((tileW - iconSize) / 2, 4, iconSize, iconSize);
            picture.SizeMode = PictureBoxSizeMode.Zoom;
            pictureSize = iconSize;
            bitmap = Files.LoadPreview(item.FullName, iconSize);
            picture.Image = bitmap;
            picture.BackColor = Color.Transparent;
            Controls.Add(picture);

            Label label = new Label();
            string text = item.Extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(item.Name) : item.Name;
            label.Text = text;
            label.SetBounds(2, iconSize + 6, tileW - 4, 38);
            label.TextAlign = ContentAlignment.TopCenter;
            label.AutoEllipsis = true;
            label.UseMnemonic=false; label.Font = new Font("Microsoft YaHei UI", 12,GraphicsUnit.Pixel);
            label.BackColor = Color.Transparent;
            Controls.Add(label);

            Hook(this);
            Hook(picture);
            Hook(label);
            if (item is DirectoryInfo)
            {
                AllowDrop = true;
                picture.AllowDrop = true;
                label.AllowDrop = true;
                foreach (Control c in new Control[] { this, picture, label })
                {
                    c.DragEnter += OnFolderDragEnter;
                    c.DragOver += OnFolderDragOver;
                    c.DragLeave += OnFolderDragLeave;
                    c.DragDrop += OnFolderDragDrop;
                }
            }
        }

        bool CanDropIntoFolder(IDataObject data)
        {
            if (data == null || !data.GetDataPresent(DataFormats.FileDrop)) return false;
            string[] paths = data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0) return false;
            string target = Path.GetFullPath(FullPath).TrimEnd('\\') + "\\";
            foreach (string raw in paths)
            {
                try
                {
                    string src = Path.GetFullPath(raw).TrimEnd('\\');
                    if (string.Equals(src + "\\", target, StringComparison.OrdinalIgnoreCase)) return false;
                    if (target.StartsWith(src + "\\", StringComparison.OrdinalIgnoreCase)) return false;
                }
                catch { return false; }
            }
            return true;
        }

        void HighlightFolder(bool on)
        {
            BackColor = on ? Files.Shift(owner.BackColor, Files.IsLight(owner.BackColor) ? -22 : 28) : Color.Transparent;
        }

        void OnFolderDragEnter(object sender, DragEventArgs e)
        {
            if ((e.AllowedEffect & DragDropEffects.Move) != 0 && CanDropIntoFolder(e.Data))
            {
                e.Effect = DragDropEffects.Move;
                HighlightFolder(true);
            }
            else e.Effect = DragDropEffects.None;
            DragGhost.Enter(owner.Handle, e);
        }

        void OnFolderDragOver(object sender, DragEventArgs e)
        {
            if ((e.AllowedEffect & DragDropEffects.Move) != 0 && CanDropIntoFolder(e.Data))
                e.Effect = DragDropEffects.Move;
            else e.Effect = DragDropEffects.None;
            DragGhost.Over(e);
        }

        void OnFolderDragLeave(object sender, EventArgs e)
        {
            if (!ClientRectangle.Contains(PointToClient(Cursor.Position)))
                HighlightFolder(false);
            DragGhost.Leave();
        }

        void OnFolderDragDrop(object sender, DragEventArgs e)
        {
            DragGhost.Drop(e);
            HighlightFolder(false);
            if (!CanDropIntoFolder(e.Data)) { DragGhost.Leave(); e.Effect = DragDropEffects.None; return; }
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            e.Effect = DragDropEffects.None; // we perform the move ourselves
            int failed = 0;
            string lastErr = null;
            bool changed = false;
            foreach (string raw in paths)
            {
                try
                {
                    string from = Path.GetFullPath(raw).TrimEnd('\\');
                    if (!Desk.Exists(from)) { failed++; continue; }
                    string dest = Files.UniqueDestination(FullPath, Path.GetFileName(from));
                    if (Directory.Exists(from)) Directory.Move(from, dest);
                    else File.Move(from, dest);
                    if (Desk.Holds(from)) { Desk.Unassign(from); changed = true; }
                }
                catch (Exception ex)
                {
                    failed++;
                    lastErr = ex.Message;
                    System.Diagnostics.Debug.WriteLine(ex);
                }
            }
            if (changed) App.RequestSave();
            if (failed > 0)
                MessageBox.Show(owner, "有 " + failed + " 项未能移入「" + Path.GetFileName(FullPath) + "」。" + (lastErr != null ? "\n" + lastErr : ""), "桌面分区");
            owner.BeginInvoke((Action)Desk.Settle);
        }

        void Hook(Control control)
        {
            control.MouseDown += OnDown;
            control.MouseMove += OnMove;
            control.MouseUp += OnUp;
            control.MouseEnter+=delegate {BackColor=Files.Shift(owner.BackColor, Files.IsLight(owner.BackColor)?-13:18);};
            control.MouseLeave+=delegate {BackColor=Color.Transparent;};
        }

        void OnDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                ShowMenu();
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks >= 2)
            {
                OpenItem();
                pressed = false;
                return;
            }
            pressed = true;
            pressAt = e.Location;
        }

        public static bool Dragging;
        void OnMove(object sender, MouseEventArgs e)
        {
            if (!pressed || e.Button != MouseButtons.Left) return;
            if (Math.Abs(e.X - pressAt.X) < 6 && Math.Abs(e.Y - pressAt.Y) < 6) return;
            pressed = false;
            var data=new DataObject();
            data.SetData(DataFormats.FileDrop,new string[]{FullPath});
            DragGhost.Begin(bitmap, Math.Max(48, Math.Min(96, pictureSize)));
            // The file already is in the desktop folder, so a drop on the desktop just takes it out of the frame.
            bool release=false;
            QueryContinueDragEventHandler watch=delegate(object source,QueryContinueDragEventArgs q){ DragGhost.Move();
                if(q.Action!=DragAction.Drop||!DesktopView.Under(Cursor.Position))return;
                q.Action=DragAction.Cancel;
                release=true;
            };
            GiveFeedbackEventHandler point=delegate(object source,GiveFeedbackEventArgs f){ DragGhost.Move();
                f.UseDefaultCursors=!DesktopView.Under(Cursor.Position);
                if(!f.UseDefaultCursors)Cursor.Current=Cursors.Default;
            };
            QueryContinueDrag+=watch;GiveFeedback+=point;
            Dragging=true;
            try{DoDragDrop(data,DragDropEffects.Move);}
            finally{DragGhost.End();Dragging=false;QueryContinueDrag-=watch;GiveFeedback-=point;}
            if(release)Release();
            else Desk.Settle();
        }
        // This tile goes away with the release, so let its own mouse or menu event finish first.
        void Release(){if(!owner.IsDisposed&&owner.IsHandleCreated)owner.BeginInvoke((Action)delegate{App.Release(owner,FullPath);});}

        void OnUp(object sender, MouseEventArgs e)
        {
            pressed = false;
        }

        void OnOpen(object sender, MouseEventArgs e)
        {
            OpenItem();
        }

        void OpenItem()
        {
            Files.Open(owner,FullPath);
        }

        void RenameItem()
        {
            bool isDir = Directory.Exists(FullPath);
            string current = Path.GetFileName(FullPath);
            string next = FramePrompt.AskFileName(owner, current, isDir);
            if (string.IsNullOrWhiteSpace(next) || string.Equals(next, current, StringComparison.Ordinal)) return;
            string dest = Path.Combine(Path.GetDirectoryName(FullPath), next);
            try {
                if (isDir) Directory.Move(FullPath, dest);
                else File.Move(FullPath, dest);
            } catch (Exception ex) {
                MessageBox.Show(owner, ex.Message, "无法重命名");
            }
            owner.BeginInvoke((Action)Desk.Settle);
        }

        void ShowMenu()
        {
            if (ShellMenu.Show(owner, FullPath, Cursor.Position, Release, RenameItem)) return;
            ContextMenuStrip menu = MenuSkin.Make();
            menu.Items.Add("打开", null, delegate { OpenItem(); });
            menu.Items.Add("在文件夹中显示",null,delegate {
                try{System.Diagnostics.Process.Start("explorer.exe","/select,\""+FullPath+"\"");}
                catch(Exception ex){MessageBox.Show(owner,ex.Message,"无法打开文件夹");}
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("移回桌面", null, delegate { Release(); });
            menu.Show(this, PointToClient(Cursor.Position));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && bitmap != null)
            {
                bitmap.Dispose();
                bitmap = null;
            }
            base.Dispose(disposing);
        }
    }

    static class ShellMenu
    {
        [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellFolder {
            void ParseDisplayName();
            void EnumObjects();
            void BindToObject();
            void BindToStorage();
            void CompareIDs();
            void CreateViewObject();
            void GetAttributesOf();
            [PreserveSig] int GetUIObjectOf(IntPtr hwndOwner, uint cidl, [In, MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, ref Guid riid, IntPtr rgfReserved, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
            void GetDisplayNameOf();
            void SetNameOf();
        }
        [ComImport, Guid("000214E4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IContextMenu {
            [PreserveSig] int QueryContextMenu(IntPtr hMenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
            [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
            [PreserveSig] int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
        }
        [ComImport, Guid("000214F4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IContextMenu2 {
            [PreserveSig] int QueryContextMenu(IntPtr hMenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
            [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
            [PreserveSig] int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
            [PreserveSig] int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
        }
        [ComImport, Guid("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IContextMenu3 {
            [PreserveSig] int QueryContextMenu(IntPtr hMenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
            [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
            [PreserveSig] int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
            [PreserveSig] int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
            [PreserveSig] int HandleMenuMsg2(uint uMsg, IntPtr wParam, IntPtr lParam, out IntPtr plResult);
        }
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct CMINVOKECOMMANDINFOEX {
            public int cbSize, fMask;
            public IntPtr hwnd, lpVerb;
            [MarshalAs(UnmanagedType.LPStr)] public string lpParameters;
            [MarshalAs(UnmanagedType.LPStr)] public string lpDirectory;
            public int nShow, dwHotKey;
            public IntPtr hIcon, lpTitle, lpVerbW;
            public string lpParametersW, lpDirectoryW, lpTitleW;
            public Point ptInvoke;
        }
        [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
        static extern int SHParseDisplayName(string name, IntPtr pbc, out IntPtr ppidl, uint sfgaoIn, out uint psfgaoOut);
        [DllImport("shell32.dll")]
        static extern int SHBindToParent(IntPtr pidl, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellFolder ppv, out IntPtr ppidlLast);
        [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr hMenu);
        [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr hMenu);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool InsertMenu(IntPtr hMenu, uint uPosition, uint uFlags, UIntPtr uIDNewItem, string lpNewItem);
        [DllImport("user32.dll")] static extern uint TrackPopupMenuEx(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

        sealed class MenuHook : NativeWindow
        {
            public IContextMenu2 Cm2;
            public IContextMenu3 Cm3;
            protected override void WndProc(ref Message m)
            {
                if (Cm3 != null && m.Msg == 0x0120) {
                    IntPtr res;
                    if (Cm3.HandleMenuMsg2((uint)m.Msg, m.WParam, m.LParam, out res) == 0) { m.Result = res; return; }
                }
                if (m.Msg == 0x0117 || m.Msg == 0x002B || m.Msg == 0x002C) {
                    if (Cm3 != null) { IntPtr res; if (Cm3.HandleMenuMsg2((uint)m.Msg, m.WParam, m.LParam, out res) == 0) { m.Result = res; return; } }
                    else if (Cm2 != null && Cm2.HandleMenuMsg((uint)m.Msg, m.WParam, m.LParam) == 0) return;
                }
                base.WndProc(ref m);
            }
        }

        static string GetVerb(IContextMenu cm, uint offset)
        {
            IntPtr buf = Marshal.AllocCoTaskMem(512);
            try {
                Marshal.WriteInt16(buf, 0);
                if (cm.GetCommandString((UIntPtr)offset, 4, IntPtr.Zero, buf, 256) == 0)
                    return Marshal.PtrToStringUni(buf) ?? "";
            } catch { }
            finally { Marshal.FreeCoTaskMem(buf); }
            return "";
        }

        public static bool Show(Form owner, string path, Point screenPos, Action onRelease, Action onRename)
        {
            IntPtr pidl = IntPtr.Zero, hMenu = IntPtr.Zero;
            IShellFolder folder = null;
            object cmObj = null;
            var hook = new MenuHook();
            try {
                uint attrs;
                if (SHParseDisplayName(path, IntPtr.Zero, out pidl, 0, out attrs) != 0 || pidl == IntPtr.Zero) return false;
                Guid iidFolder = new Guid("000214E6-0000-0000-C000-000000000046");
                IntPtr child;
                if (SHBindToParent(pidl, ref iidFolder, out folder, out child) != 0 || folder == null) return false;
                Guid iidCm = new Guid("000214E4-0000-0000-C000-000000000046");
                if (folder.GetUIObjectOf(owner.Handle, 1, new IntPtr[] { child }, ref iidCm, IntPtr.Zero, out cmObj) != 0 || cmObj == null) return false;

                var cm = (IContextMenu)cmObj;
                hook.Cm2 = cmObj as IContextMenu2;
                hook.Cm3 = cmObj as IContextMenu3;
                hMenu = CreatePopupMenu();
                if (hMenu == IntPtr.Zero) return false;

                uint flags = 0x00000000 | 0x00000004 | 0x00000010; // CMF_NORMAL | CMF_EXPLORE | CMF_CANRENAME
                if ((Control.ModifierKeys & Keys.Shift) != 0) flags |= 0x00000100; // CMF_EXTENDEDVERBS
                if (cm.QueryContextMenu(hMenu, 0, 1, 0x7FFE, flags) < 0) return false;

                const uint IdRelease = 0x7FFF;
                uint count = (uint)Math.Max(0, GetMenuItemCount(hMenu));
                InsertMenu(hMenu, count, 0x0400 | 0x0800, UIntPtr.Zero, null); // MF_BYPOSITION | MF_SEPARATOR
                InsertMenu(hMenu, count + 1, 0x0400 | 0x0000, (UIntPtr)IdRelease, "移回桌面");

                hook.AssignHandle(owner.Handle);
                uint cmd = TrackPopupMenuEx(hMenu, 0x0100 | 0x0002, screenPos.X, screenPos.Y, owner.Handle, IntPtr.Zero);
                hook.ReleaseHandle();

                if (cmd == IdRelease) { onRelease(); return true; }
                if (cmd >= 1 && cmd <= 0x7FFE) {
                    uint offset = cmd - 1;
                    string verb = GetVerb(cm, offset);
                    if (string.Equals(verb, "rename", StringComparison.OrdinalIgnoreCase)) { onRename(); return true; }
                    var ici = new CMINVOKECOMMANDINFOEX();
                    ici.cbSize = Marshal.SizeOf(typeof(CMINVOKECOMMANDINFOEX));
                    ici.fMask = 0x00004000 | 0x20000000; // CMIC_MASK_UNICODE | CMIC_MASK_PTINVOKE
                    ici.hwnd = owner.Handle;
                    ici.lpVerb = (IntPtr)offset;
                    ici.lpVerbW = (IntPtr)offset;
                    ici.nShow = 1;
                    ici.ptInvoke = screenPos;
                    cm.InvokeCommand(ref ici);
                    owner.BeginInvoke((Action)Desk.Settle);
                }
                return true;
            } catch (Exception ex) {
                System.Diagnostics.Debug.WriteLine(ex);
                return false;
            } finally {
                if (hook.Handle != IntPtr.Zero) hook.ReleaseHandle();
                if (hMenu != IntPtr.Zero) DestroyMenu(hMenu);
                if (cmObj != null && Marshal.IsComObject(cmObj)) Marshal.ReleaseComObject(cmObj);
                if (folder != null && Marshal.IsComObject(folder)) Marshal.ReleaseComObject(folder);
                if (pidl != IntPtr.Zero) Marshal.FreeCoTaskMem(pidl);
            }
        }
    }

    // Per-pixel alpha floating icon that follows the mouse during OLE drags.
    // WS_EX_TRANSPARENT makes all hit-testing and drops pass straight through to folders, frames, and the desktop.
    static class DragGhost
    {
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [DllImport("user32.dll", SetLastError=true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref Point pptDst, ref SIZE psize, IntPtr hdcSrc, ref Point pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        sealed class GhostForm : Form
        {
            public int SizePx;
            public GhostForm(int size) {
                SizePx = size;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                ClientSize = new Size(size, size);
            }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams {
                get {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= 0x80000 | 0x20 | 0x08000000 | 0x80; // LAYERED | TRANSPARENT | NOACTIVATE | TOOLWINDOW
                    return cp;
                }
            }
            public void SetBitmap(Bitmap src, Point cursor)
            {
                IntPtr screenDc = GetDC(IntPtr.Zero);
                IntPtr memDc = CreateCompatibleDC(screenDc);
                IntPtr hBmp = IntPtr.Zero, oldBmp = IntPtr.Zero;
                try {
                    using (var canvas = new Bitmap(SizePx, SizePx, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                    using (var g = Graphics.FromImage(canvas)) {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.Clear(Color.Transparent);
                        double ratio = Math.Min((double)SizePx / src.Width, (double)SizePx / src.Height);
                        int dw = Math.Max(1, (int)Math.Round(src.Width * ratio));
                        int dh = Math.Max(1, (int)Math.Round(src.Height * ratio));
                        g.DrawImage(src, (SizePx - dw) / 2, (SizePx - dh) / 2, dw, dh);
                        hBmp = canvas.GetHbitmap(Color.FromArgb(0));
                    }
                    oldBmp = SelectObject(memDc, hBmp);
                    var dst = new Point(cursor.X - SizePx / 2, cursor.Y - SizePx / 2);
                    var size = new SIZE { cx = SizePx, cy = SizePx };
                    var srcPt = new Point(0, 0);
                    var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 195, AlphaFormat = 1 };
                    UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref srcPt, 0, ref blend, 2);
                } finally {
                    if (oldBmp != IntPtr.Zero) SelectObject(memDc, oldBmp);
                    if (hBmp != IntPtr.Zero) DeleteObject(hBmp);
                    DeleteDC(memDc);
                    ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
        }

        static GhostForm current;
        public static void Begin(Bitmap source, int size)
        {
            End();
            if (source == null) return;
            try {
                int s = Math.Max(36, Math.Min(96, size));
                var g = new GhostForm(s);
                Point p = Cursor.Position;
                g.Location = new Point(p.X - s / 2, p.Y - s / 2);
                g.Show();
                g.SetBitmap(source, p);
                SetWindowPos(g.Handle, (IntPtr)(-1), p.X - s / 2, p.Y - s / 2, s, s, 0x0010 | 0x0001 | 0x0040);
                current = g;
            } catch (Exception ex) {
                System.Diagnostics.Debug.WriteLine(ex);
                End();
            }
        }
        public static void Move()
        {
            GhostForm g = current;
            if (g == null || g.IsDisposed || !g.IsHandleCreated) return;
            Point p = Cursor.Position;
            SetWindowPos(g.Handle, (IntPtr)(-1), p.X - g.SizePx / 2, p.Y - g.SizePx / 2, 0, 0, 0x0010 | 0x0001 | 0x0004);
        }
        public static void End()
        {
            GhostForm g = current;
            current = null;
            if (g != null && !g.IsDisposed) {
                try { g.Close(); g.Dispose(); } catch { }
            }
        }
        public static void Enter(IntPtr hwnd, DragEventArgs e) { Move(); }
        public static void Over(DragEventArgs e) { Move(); }
        public static void Leave() { }
        public static void Drop(DragEventArgs e) { End(); }
    }
    static class NativeRelease
    {
        [DllImport("user32.dll")]
        static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        public static void Drag(IntPtr handle)
        {
            ReleaseCapture();
            SendMessage(handle, 0xA1, 2, 0);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Environment.SetEnvironmentVariable("ELECTRON_RUN_AS_NODE", null);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool created;
            using (Mutex mutex = new Mutex(true, @"Local\DeskPartitions.Main", out created))
            {
                if (!created)
                {
                    EventWaitHandle signal;
                    if(EventWaitHandle.TryOpenExisting(@"Local\DeskPartitions.Show",out signal))using(signal)signal.Set();
                    return;
                }
                var signalShow=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DeskPartitions.Show");
                try{App.Start();}catch(Exception ex){
                    MessageBox.Show("未能加载分区，文件仍保存在原目录。"+Environment.NewLine+ex.Message,"桌面分区");
                    return;
                }
                var timer=new System.Windows.Forms.Timer{Interval=250};
                timer.Tick+=delegate {if(signalShow.WaitOne(0))App.ShowAll();App.Tick();};
                timer.Start();
                if (App.Config.Frames.Count == 0) App.Home.Show();
                Application.Run();
            }
        }
    }
}
