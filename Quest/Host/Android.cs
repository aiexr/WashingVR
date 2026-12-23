using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Graphics = Android.Graphics;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using WashingVR.ChartImport;
using WashingVR.Gameplay;

namespace WashingVR.Quest;

[Activity(Label="WashingVR", MainLauncher=true, Exported=true,
    LaunchMode=LaunchMode.SingleTask, ScreenOrientation=ScreenOrientation.Landscape,
    ConfigurationChanges=ConfigChanges.ScreenSize | ConfigChanges.Orientation |
        ConfigChanges.KeyboardHidden | ConfigChanges.UiMode | ConfigChanges.ScreenLayout)]
[IntentFilter(new[]{Intent.ActionMain},Categories=new[]{"com.oculus.intent.category.VR",Intent.CategoryLauncher})]
public sealed class MainActivity : Activity
{
    volatile bool resumed, closing;
    static readonly object renderLock = new();

    protected override void OnCreate(Bundle state)
    {
        base.OnCreate(state);
        Window.AddFlags(WindowManagerFlags.KeepScreenOn);
        new Thread(Render) { Name = "WashingVR XR", IsBackground = true }.Start();
    }
    protected override void OnResume() { base.OnResume(); resumed = true; }
    protected override void OnPause() { resumed = false; base.OnPause(); }
    protected override void OnDestroy() { closing = true; base.OnDestroy(); }

    void Render()
    {
        lock (renderLock)
        {
            PulseDirector game = null;
            try
            {
                while (!resumed && !closing) Thread.Sleep(10);
                if (closing) return;
                Platform.Open(this);
                game = new PulseDirector();
                bool focused = false;
                while (!closing)
                {
                    int state = Platform.Begin(out var input);
                    if (state == -1) break;
                    if (state < 0) throw new InvalidOperationException("OpenXR frame failed");
                    bool active = resumed && state == 2;
                    if (state > 0 || focused)
                    {
                        var scene = game.Draw(input,active);
                        if (state > 0) Platform.Finish(ref scene);
                    }
                    focused = active;
                }
            }
            catch (Exception error) { Android.Util.Log.Error("WashingVR", error.ToString()); }
            finally
            {
                try { game?.Close(); }
                catch (IOException e) { Android.Util.Log.Error("WashingVR",e.Message); }
                finally { Platform.Close(); }
                if (!closing) RunOnUiThread(Finish);
            }
        }
    }
}

static unsafe partial class Platform
{
    static nint app;
    static Android.Content.Res.AssetManager assets;
    public static string Import { get; private set; }

    public static void Open(Activity activity)
    {
        assets = activity.Assets;
        Import = Path.Combine((activity.GetExternalFilesDir(null) ?? activity.FilesDir).AbsolutePath,"Import");
        Directory.CreateDirectory(Import);
        PlayerPrefs.Open(activity.FilesDir.AbsolutePath);
        app = quest_create(JNIEnv.Handle, activity.Handle, assets.Handle);
        if (app == 0) throw new InvalidOperationException("OpenXR initialization failed");
    }
    public static void Close()
    {
        if (app != 0) quest_destroy(app);
        app = 0;
        assets = null;
    }
    public static byte[] Asset(string name)
    {
        using var stream = assets.Open(name);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
    public static byte[] Font(string name)
    {
        using var stream = assets.Open(name+".bin");
        byte[] widths = new byte[96];
        stream.ReadExactly(widths);
        return widths;
    }
    public static int Begin(out FrameInput input) => quest_begin(app,out input);
    public static float[] RefreshRates()
    {
        int count = quest_refresh_rates(app,0,null);
        if (count <= 0) return [];
        var rates = new float[count];
        fixed (float* data = rates)
            return quest_refresh_rates(app,count,data) == count ? rates : [];
    }
    public static float CurrentRate() => quest_current_rate(app);
    public static bool RequestRate(float hz) => quest_request_rate(app,hz) != 0;
    public static void Finish(ref SceneState state)
    {
        if (quest_finish(app,ref state) != 0) throw new InvalidOperationException("Stereo presentation failed");
    }
    public static void Center() => quest_center(app);
    public static void Pulse(int hand,float strength,float duration) => quest_pulse(app,hand,strength,duration);
    public static void Upload(int slot,Span<Vertex> data,Span<int> indices)
    {
        fixed (Vertex* v = data)
        fixed (int* i = indices) quest_upload(app,slot,v,data.Length,i,indices.Length);
    }
    public static int[] DecodeCover(string path)
    {
        const int size = CoverCache.Size;
        using var options = new Graphics.BitmapFactory.Options { InJustDecodeBounds = true };
        using var bounds = Graphics.BitmapFactory.DecodeFile(path,options);
        int w = options.OutWidth, h = options.OutHeight;
        if (w <= 0 || h <= 0 || w > 8192 || h > 8192 || (long)w*h > 32000000) return null;
        options.InJustDecodeBounds = false;
        int sample = 1;
        while (Math.Max(w,h) / sample > size*2) sample *= 2;
        options.InSampleSize = sample;
        using var image = Graphics.BitmapFactory.DecodeFile(path,options);
        if (image == null) return null;
        int side = Math.Min(image.Width,image.Height);
        int x = (image.Width-side)/2, y = (image.Height-side)/2;
        using var src = new Graphics.Rect(x,y,x+side,y+side);
        using var dst = new Graphics.Rect(0,0,size,size);
        using var thumb = Graphics.Bitmap.CreateBitmap(size,size,Graphics.Bitmap.Config.Argb8888);
        using var canvas = new Graphics.Canvas(thumb);
        using var paint = new Graphics.Paint(Graphics.PaintFlags.FilterBitmap);
        canvas.DrawBitmap(image,src,dst,paint);
        int[] pixels = new int[size*size];
        thumb.GetPixels(pixels,0,size,0,0,size,size);
        return pixels;
    }

    [DllImport(Library)] static extern void quest_cover(nint app,int slot,int* pixels);
    static bool loggedCover;
    public static void Cover(int slot,int[] pixels)
    {
        fixed (int* data = pixels) quest_cover(app,slot,data);
        if (!loggedCover) Android.Util.Log.Info("WashingVR","Uploaded first song cover");
        loggedCover = true;
    }

    [DllImport(Library)] static extern void quest_glyph(nint app,int slot,byte* pixels);
    public static void Glyph(int slot,byte[] pixels)
    {
        fixed (byte* data = pixels) quest_glyph(app,slot,data);
    }
    public static nint Audio(LocalSong song)
    {
        fixed (float* pcm = song.Samples)
            return music_create(pcm,song.Samples.Length,song.Rate,song.Channels);
    }
    const string Library = "washing";
    [DllImport(Library)] static extern nint quest_create(nint environment,nint activity,nint assets);
    [DllImport(Library)] static extern int quest_begin(nint app,out FrameInput input);
    [DllImport(Library)] static extern int quest_refresh_rates(nint app,int capacity,float* rates);
    [DllImport(Library)] static extern float quest_current_rate(nint app);
    [DllImport(Library)] static extern int quest_request_rate(nint app,float hz);
    [DllImport(Library)] static extern int quest_finish(nint app,ref SceneState state);
    [DllImport(Library)] static extern void quest_center(nint app);
    [DllImport(Library)] static extern void quest_pulse(nint app,int hand,float strength,float duration);
    [DllImport(Library)] static extern void quest_upload(nint app,int slot,Vertex* data,int length,int* indices,int count);
    [DllImport(Library)] static extern void quest_destroy(nint app);
    [DllImport(Library)] static extern nint music_create(float* pcm,int length,int rate,int channels);
    [DllImport(Library)] public static extern void music_seek(nint stream,double position,float speed,double offset,int preview);
    [DllImport(Library)] public static extern void music_stop(nint stream);
    [DllImport(Library)] public static extern double music_time(nint stream);
    [DllImport(Library)] public static extern void music_destroy(nint stream);
}
