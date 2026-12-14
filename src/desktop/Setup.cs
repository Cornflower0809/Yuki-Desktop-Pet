using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyProduct("Yuki Desktop Pet")]
[assembly: AssemblyVersion("1.7.0.0")]
#if UNINSTALL
[assembly: AssemblyTitle("Yuki Desktop Pet Uninstaller")]
#else
[assembly: AssemblyTitle("Yuki Desktop Pet Setup")]
#endif

internal static class Setup
{
    const string Title = "白雪 · Yuki 桌宠";
    static readonly Assembly Self = Assembly.GetExecutingAssembly();
    static string root, app, uninstaller, settings, link;
    static bool Same(string a, string b)
    {
        return !String.IsNullOrEmpty(a) && Path.IsPathRooted(a) &&
            String.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
    }
    static string Folder(Environment.SpecialFolder kind)
    {
        string path = Environment.GetFolderPath(kind);
        if (String.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || !Directory.Exists(path))
            throw new IOException("无法确定 Windows 文件夹位置。" );
        return Path.GetFullPath(path);
    }
    static void Check(string path, bool dir)
    {
        FileAttributes a;
        try { a = File.GetAttributes(path); }
        catch (FileNotFoundException) { return; }
        catch (DirectoryNotFoundException) { return; }
        if ((a & FileAttributes.ReparsePoint) != 0 || ((a & FileAttributes.Directory) != 0) != dir)
            throw new IOException("检测到链接或类型异常的路径，操作已停止。\n" + path);
    }
    static void Paths()
    {
#if UNINSTALL
        root = Path.GetDirectoryName(Self.Location);
        if (!String.Equals(Path.GetFileName(root), "YukiPet-1.7", StringComparison.OrdinalIgnoreCase)) throw new IOException("请在原安装目录里运行卸载程序。");
#else
        if (root == null) throw new IOException("请选择安装位置。");
#endif
        app = Path.Combine(root, "Yuki.exe");
        uninstaller = Path.Combine(root, "Uninstall.exe");
        settings = Path.Combine(root, "Yuki.settings.json");
        try { link = Path.Combine(Folder(Environment.SpecialFolder.DesktopDirectory), "白雪 · Yuki.lnk"); } catch { link=null; }
        Check(root, true); Check(app, false); Check(uninstaller, false); Check(settings, false);
    }
    static bool Shortcut(bool create)
    {
        Check(link, false);
        bool exists = File.Exists(link);
        if (!create && !exists) return false;
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        dynamic shortcut = shell.CreateShortcut(link);
        if (exists && (!Same((string)shortcut.TargetPath, app) || !String.IsNullOrEmpty((string)shortcut.Arguments)))
            return false;
        if (create)
        {
            shortcut.TargetPath = app;
            shortcut.WorkingDirectory = root;
            shortcut.IconLocation = app + ",0";
            shortcut.Description = Title;
            shortcut.Save();
        }
        return true;
    }
    static void CheckOwnership()
    {
        foreach (var f in new[]{app, uninstaller}) if (File.Exists(f) && FileVersionInfo.GetVersionInfo(f).ProductName != "Yuki Desktop Pet") throw new IOException("安装目录内有同名的其他程序，已停止操作。\n" + f);
        if (File.Exists(settings) && !File.Exists(app) && !File.Exists(uninstaller)) throw new IOException("目录中已存在其他设置文件，已停止安装。");
    }
    static void RequireClosed()
    {
        foreach (Process p in Process.GetProcessesByName("Yuki"))
        using (p)
        {
            try { if (!p.HasExited && Same(p.MainModule.FileName, app)) throw new IOException("请先退出正在运行的白雪桌宠，再重试。"); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }
#if UNINSTALL
    static void WaitForApp(int pid)
    {
        Process p;
        try { p = Process.GetProcessById(pid); }
        catch (ArgumentException) { return; } // The app can exit before the CLR starts.
        using (p)
        {
            try
            {
                if (p.HasExited) return;
                if (!Same(p.MainModule.FileName, app)) throw new IOException("请求进程与安装路径不匹配。");
                if (!p.WaitForExit(20000)) throw new IOException("桌宠尚未退出，请稍后双击卸载程序重试。");
            }
            catch (InvalidOperationException) { if (!p.HasExited) throw; }
            catch (System.ComponentModel.Win32Exception) { if (!p.HasExited) throw; }
        }
    }
    static void DeleteSelfAfterExit()
    {
        // Wait for the locked image. Only remove the matching binary and an empty directory.
        string hash;
        using (SHA256 sha = SHA256.Create())
        using (Stream f = File.OpenRead(uninstaller)) hash = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "");
        string command = "$ErrorActionPreference='Stop'; $p=Get-Process -Id " + Process.GetCurrentProcess().Id + " -ErrorAction SilentlyContinue;" +
            "if($p){$p.WaitForExit()};$d='" + root.Replace("'","''") + "';" +
            "$u=[IO.Path]::Combine($d,'Uninstall.exe');" +
            "if(([IO.File]::GetAttributes($d) -band 1024) -or ([IO.File]::GetAttributes($u) -band 1024)){exit 1};" +
            "if((Get-FileHash -LiteralPath $u -Algorithm SHA256).Hash -ne '" + hash + "'){exit 1};" +
            "[IO.File]::Delete($u);if([IO.Directory]::GetFileSystemEntries($d).Length -eq 0){[IO.Directory]::Delete($d,$false)}";
        string ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        Process.Start(new ProcessStartInfo(ps, "-NoLogo -NoProfile -NonInteractive -Command \"" + command + "\"") {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory }).Dispose();
    }
    static void Run(string[] args)
    {
        if (!Same(Self.Location, uninstaller)) throw new IOException("请在桌宠安装目录中启动 Uninstall.exe。");
        if (args.Length == 0)
        {
            if (MessageBox.Show("确认卸载白雪桌宠并删除其设置和桌面快捷方式？\n其他文件和模型将保留。", Title,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        }
        else
        {
            int pid;
            if (args.Length != 2 || args[0] != "--remove" || !Int32.TryParse(args[1], out pid) || pid <= 0)
                throw new ArgumentException("卸载参数无效。");
            WaitForApp(pid);
        }
        RequireClosed(); Paths();
        CheckOwnership();
        try { if (link!=null && Shortcut(false)) File.Delete(link); } catch { MessageBox.Show("桌面快捷方式无法移除，可稍后手动删除。", Title); }
        File.Delete(app); File.Delete(settings);
        DeleteSelfAfterExit();
    }
#else
    static void Extract(string target)
    {
        string tmp = Path.Combine(root, Guid.NewGuid().ToString("N") + ".tmp");
        using (Stream input = Self.GetManifestResourceStream(Path.GetFileName(target)))
        {
            if (input == null || input.Length == 0) throw new InvalidDataException("安装资源缺失。");
            using (Stream output = File.Open(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) input.CopyTo(output);
        }
        try
        {
            Check(root, true); Check(target, false);
            if (File.Exists(target)) File.Replace(tmp, target, null);
            else File.Move(tmp, target);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
    static void Run(string[] args)
    {
        if (args.Length != 0) throw new ArgumentException("请直接双击安装程序。");
        using(var pick=new FolderBrowserDialog { Description="选择可写入的位置（例如下载文件夹）。程序会自动新建 YukiPet-1.7 子文件夹。",ShowNewFolderButton=true }) {
            while(true){
                if(pick.ShowDialog()!=DialogResult.OK)return;
                root=Path.Combine(Path.GetFullPath(pick.SelectedPath),"YukiPet-1.7");
                try { Paths(); RequireClosed(); CheckOwnership(); Directory.CreateDirectory(root); Check(root,true); Extract(uninstaller); Extract(app); break; }
                catch(Exception e){ if(MessageBox.Show("无法安装到这个位置，请换一个文件夹。\n"+e.Message,Title,MessageBoxButtons.RetryCancel,MessageBoxIcon.Warning)!=DialogResult.Retry)return; }
            }
        }
        bool shortcut=false;try {shortcut=link!=null && Shortcut(true);}catch{}
        if(!shortcut)MessageBox.Show("已安装，未能创建桌面快捷方式。下次可直接打开\n"+app,Title);
        Process.Start(new ProcessStartInfo(app) { WorkingDirectory = root, UseShellExecute = false }).Dispose();
    }
#endif
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            bool owner;
            using (Mutex guard = new Mutex(true, @"Local\YukiDesktopPet.Setup.0392E4D8", out owner))
            {
                if (!owner) throw new IOException("另一个安装或卸载操作正在进行。");
                try {
#if UNINSTALL
                    Paths();
#endif
                    Run(args); }
                finally { guard.ReleaseMutex(); }
            }
            return 0;
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error); return 1; }
    }
}

