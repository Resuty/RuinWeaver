using System;
using System.IO;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Collections;
using Process=System.Diagnostics.Process;
using ProcessStartInfo=System.Diagnostics.ProcessStartInfo;

public static class BattleFilmTemporary
{
    static BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
    static object Call(string name,params object[] args)=>typeof(BattlePlayCheck).GetMethod(name,flags).Invoke(null,args);
    static IEnumerator Step(string name,params object[] args)=>(IEnumerator)Call(name,args);
    static bool done;
    const int fps=24;
    [MenuItem("Tools/Runecaster/Record Complete Battle")]
    public static void Run()
    {
        if(!Application.isPlaying)throw new Exception("Enter Play Mode.");
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        var host=UnityEngine.Object.FindFirstObjectByType<RuneThrowController>();
        done=false;
        host.StartCoroutine(Record());
        host.StartCoroutine(Play());
    }
    static IEnumerator Play()
    {
        var keys=InputSystem.AddDevice<Keyboard>();var mouse=InputSystem.AddDevice<Mouse>();
        typeof(BattlePlayCheck).GetField("keys",flags).SetValue(null,keys);
        typeof(BattlePlayCheck).GetField("mouse",flags).SetValue(null,mouse);
        string[] names={"Crack","Seal","Resonance"};
        typeof(BattlePlayCheck).GetField("types",flags).SetValue(null,Array.ConvertAll(names,n=>AssetDatabase.LoadAssetAtPath<RuneData>("Assets/Runecaster/Data/Runes/"+n+".asset")));
        yield return new WaitForSeconds(1.2f);
        yield return Step("Begin");
        var hud=UnityEngine.Object.FindFirstObjectByType<BattleHud>();
        int turns=0;
        while(hud.resolver.GetBattleResult()==BattleResult.Ongoing && turns<120)
        {
            int target=(int)Call("Choose",true);
            yield return Step("KeyPress",new[]{Key.Q,Key.W,Key.E}[target]);
            yield return new WaitForSeconds(.22f);
            yield return Step("Throw",turns%4==1);
            yield return new WaitForSeconds(.22f);
            turns++;
        }
        yield return new WaitForSeconds(2f);
        done=true;
        InputSystem.RemoveDevice(keys);InputSystem.RemoveDevice(mouse);
        Debug.Log("RUNE_FILM_RESULT "+hud.resolver.GetBattleResult()+" "+turns);
    }
    const string encoder=@"C:\Users\PC_User\Desktop\tools\ffmpeg\bin\ffmpeg.exe";
    static Process Ffmpeg(string args,bool pipe=false)
    {
        var info=new ProcessStartInfo(encoder,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=pipe};
        return Process.Start(info);
    }
    static IEnumerator Record()
    {
        string dir=Path.GetFullPath("Library");string video=Path.Combine(dir,"BattleCapture.mp4");
        string raw=Path.Combine(dir,"BattleCapture.pcm");string output=Path.GetFullPath("Builds/Verification/Battle.mp4");
        int w=Screen.width,h=Screen.height;
        Time.captureFramerate=fps;
        int channels=AudioSettings.speakerMode==AudioSpeakerMode.Mono?1:2;
        bool audio=AudioRenderer.Start();
        if(!audio)throw new Exception("AudioRenderer unavailable");
        var tex=new Texture2D(w,h,TextureFormat.RGB24,false);var bytes=new byte[w*h*3];
        var process=Ffmpeg($"-hide_banner -loglevel error -y -f rawvideo -pixel_format rgb24 -video_size {w}x{h} -framerate {fps} -i pipe:0 -vf vflip -threads 6 -c:v libx264 -preset veryfast -crf 21 -pix_fmt yuv420p \"{video}\"",true);
        var pipe=process.StandardInput.BaseStream;
        using(var pcm=new FileStream(raw,FileMode.Create))
        {
            int frames=0;var end=new WaitForEndOfFrame();
            while(!done && frames<fps*210)
            {
                yield return end;
                tex.ReadPixels(new Rect(0,0,w,h),0,0,false);
                tex.GetRawTextureData<byte>().CopyTo(bytes);
                pipe.Write(bytes,0,bytes.Length);
                int samples=AudioRenderer.GetSampleCountForCaptureFrame()*channels;
                var data=new NativeArray<float>(samples,Allocator.Temp);
                AudioRenderer.Render(data);
                var ab=data.Reinterpret<byte>(4).ToArray();
                pcm.Write(ab,0,ab.Length);data.Dispose();frames++;
            }
            Debug.Log("RUNE_FILM_FRAMES "+frames+" pcm="+pcm.Length);
        }
        AudioRenderer.Stop();Time.captureFramerate=0;
        UnityEngine.Object.Destroy(tex);
        pipe.Close();process.WaitForExit();
        if(process.ExitCode!=0)throw new Exception("Video encoding failed");
        var mux=Ffmpeg($"-hide_banner -loglevel error -y -i \"{video}\" -f f32le -ar {AudioSettings.outputSampleRate} -ac {channels} -i \"{raw}\" -c:v copy -c:a aac -b:a 128k -movflags +faststart -shortest \"{output}\"");
        mux.WaitForExit();
        if(mux.ExitCode!=0||!done)throw new Exception("Incomplete film");
        File.Delete(video);File.Delete(raw);Debug.Log("RUNE_FILM_OK "+output);
    }
}