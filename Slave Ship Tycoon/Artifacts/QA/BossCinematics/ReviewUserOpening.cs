var go=new UnityEngine.GameObject("QAUserOpeningVideo");go.hideFlags=UnityEngine.HideFlags.HideAndDontSave;
var player=go.AddComponent<UnityEngine.Video.VideoPlayer>();player.playOnAwake=false;player.audioOutputMode=UnityEngine.Video.VideoAudioOutputMode.None;
var rt=new UnityEngine.RenderTexture(540,960,0);player.renderMode=UnityEngine.Video.VideoRenderMode.RenderTexture;player.targetTexture=rt;player.sendFrameReadyEvents=true;
double[] times={0,1,2.5,4};int index=0;
player.frameReady+=(v,frame)=>{if(index>=times.Length||v.time<times[index])return;var old=UnityEngine.RenderTexture.active;UnityEngine.RenderTexture.active=rt;var image=new UnityEngine.Texture2D(540,960,UnityEngine.TextureFormat.RGB24,false);image.ReadPixels(new UnityEngine.Rect(0,0,540,960),0,0);image.Apply();System.IO.File.WriteAllBytes("Artifacts/QA/BossCinematics/UserReference-"+index+".png",image.EncodeToPNG());UnityEngine.RenderTexture.active=old;UnityEngine.Object.Destroy(image);index++;if(index==times.Length){v.Stop();UnityEngine.Object.Destroy(go);rt.Release();UnityEngine.Object.Destroy(rt);}};
player.prepareCompleted+=v=>v.Play();player.errorReceived+=(v,error)=>UnityEngine.Debug.LogError("User video QA: "+error);
player.url="C:/Users/sobin/AppData/Local/Packages/Microsoft.ScreenSketch_8wekyb3d8bbwe/TempState/Recordings/20261028-0220-16.4678106.mp4";player.Prepare();return "Preparing reference video";
