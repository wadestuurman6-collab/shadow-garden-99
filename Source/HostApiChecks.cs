using System;
using System.Runtime.InteropServices;
using MusicBeePlugin;

internal static class HostApiChecks
{
    private delegate bool OpaqueHostMute();
    private delegate float OpaqueHostVolume();
    private delegate bool OpaqueHostSetVolume(float value);
    private delegate bool OpaqueHostAction();
    private delegate string OpaqueHostArtwork();
    private delegate string ArtworkSignature();
    private static int checks;
    private static void Verify(bool value, string label)
    { checks++; if (!value) throw new Exception("FAILED: " + label); Console.WriteLine("PASS " + label); }
    private static bool Throws(Action action)
    { try { action(); return false; } catch (ArgumentException) { return true; } }
    private sealed class Host
    {
        public bool Muted;
        public float Volume = .65f;
        public int Actions;
        public bool ReadMute() { return Muted; }
        public float ReadVolume() { return Volume; }
        public bool WriteVolume(float value) { Volume = value; return true; }
        public bool Action() { Actions++; return true; }
    }
    private static Plugin.KaraokeLyricsControl.SingingGetMuteDelegate ClosedCallback(out WeakReference original)
    {
        var host = new Host { Muted = true };
        OpaqueHostMute callback = host.ReadMute; original = new WeakReference(callback);
        return HostApiDelegates.Bind<Plugin.KaraokeLyricsControl.SingingGetMuteDelegate>(callback);
    }
    private static bool StaticMute() { return true; }
    private static int Main()
    {
        try
        {
            var host = new Host();
            OpaqueHostMute mute = host.ReadMute;
            var mapped = HostApiDelegates.Get<Plugin.KaraokeLyricsControl.SingingGetMuteDelegate>(Marshal.GetFunctionPointerForDelegate(mute));
            Verify(!mapped(), "A private foreign host mute delegate can be read without casting its concrete type");
            host.Muted = true; Verify(mapped(), "The bound mute callback continues reading live host state");
            var same = new Plugin.KaraokeLyricsControl.SingingGetMuteDelegate(host.ReadMute);
            Verify(Object.ReferenceEquals(same, HostApiDelegates.Bind<Plugin.KaraokeLyricsControl.SingingGetMuteDelegate>(same)), "An already matching callback remains unchanged");
            OpaqueHostVolume read = host.ReadVolume; OpaqueHostSetVolume write = host.WriteVolume;
            var readMapped = HostApiDelegates.Get<Plugin.KaraokeLyricsControl.SingingGetVolumeDelegate>(Marshal.GetFunctionPointerForDelegate(read));
            var writeMapped = HostApiDelegates.Get<Plugin.KaraokeLyricsControl.SingingSetVolumeDelegate>(Marshal.GetFunctionPointerForDelegate(write));
            Verify(Math.Abs(readMapped()-.65f)<.001f, "The foreign volume getter preserves its float return value");
            Verify(writeMapped(.23f) && Math.Abs(host.Volume-.23f)<.001f, "The foreign volume setter receives its argument and returns success");
            using (var lease = new MusicBeeVolumeLease(()=>readMapped(),value=>writeMapped(value)))
            { lease.Acquire(); Verify(host.Volume==0 && lease.StillOwned(), "The real volume lease silences the original through foreign host callbacks"); }
            Verify(Math.Abs(host.Volume-.23f)<.001f, "Volume restoration calls the same host setter after the backing stops");
            OpaqueHostAction action = host.Action;
            var actionMapped = HostApiDelegates.Get<Plugin.PlayerActionDelegate>(Marshal.GetFunctionPointerForDelegate(action));
            Verify(actionMapped() && host.Actions==1, "Transport actions invoke a foreign host callback exactly once");
            OpaqueHostArtwork artwork = ()=>"cover café.png";
            Verify(HostApiDelegates.Get<ArtworkSignature>(Marshal.GetFunctionPointerForDelegate(artwork))()=="cover café.png", "A host artwork callback preserves a Unicode string result");
            OpaqueHostMute staticCallback = StaticMute;
            Verify(HostApiDelegates.Bind<Plugin.KaraokeLyricsControl.SingingGetMuteDelegate>(staticCallback)(), "Static host callbacks remain callable through the public delegate Invoke");
            int called = 0; OpaqueHostMute multicast = ()=>{called++;return false;}; multicast += ()=>{called++;return true;};
            Verify(HostApiDelegates.Bind<Plugin.KaraokeLyricsControl.SingingGetMuteDelegate>(multicast)() && called==2, "Binding preserves the whole multicast invocation list and its final result");
            WeakReference original; var kept = ClosedCallback(out original); GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Verify(original.IsAlive && kept(), "The bound callback retains the original delegate and its host after collection");
            Verify(Throws(()=>HostApiDelegates.Get<Plugin.PlayerActionDelegate>(IntPtr.Zero)), "An absent callback is rejected before marshaling");
            Verify(Throws(()=>HostApiDelegates.Bind<Plugin.PlayerActionDelegate>(null)), "A null callback gives an explicit argument failure");
            Verify(Throws(()=>HostApiDelegates.Bind<string>(mute)), "Non-delegate signatures are rejected");
            Verify(Throws(()=>HostApiDelegates.Bind<Plugin.KaraokeLyricsControl.SingingGetVolumeDelegate>(mute)), "Incompatible callback signatures cannot silently bind");
            string storageFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(),"SG_Host_Metadata_"+Guid.NewGuid().ToString("N"));
            var storage = new Plugin.Setting_GetPersistentStoragePathDelegate(()=>storageFolder);
            var api = new Plugin.MusicBeeApiInterface { Setting_GetPersistentStoragePath = storage };
            IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Plugin.MusicBeeApiInterface)));
            try
            {
                Marshal.StructureToPtr(api,memory,false); var plugin = new Plugin(); var info = plugin.Initialise(memory);
                Verify(info.VersionMajor==35 && info.VersionMinor==0 && info.Revision==0, "MusicBee's plugin metadata identifies the 35.0.0 release");
                plugin.Close(Plugin.PluginCloseReason.MusicBeeClosing);
            }
            finally
            {
                Marshal.DestroyStructure(memory,typeof(Plugin.MusicBeeApiInterface)); Marshal.FreeHGlobal(memory); GC.KeepAlive(storage);
                try { System.IO.Directory.Delete(storageFolder,true); } catch (Exception) { }
            }
            GC.KeepAlive(mute); GC.KeepAlive(read); GC.KeepAlive(write); GC.KeepAlive(action); GC.KeepAlive(artwork); GC.KeepAlive(kept);
            Console.WriteLine("ALL HOST CALLBACK CHECKS PASSED ("+checks+")"); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

