#if UNITY_ANDROID
using System.IO;
using System.Xml.Linq;
using UnityEditor.Android;

namespace RiftRivet.Editor
{
    public sealed class RadioManifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder=>1000;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var file=Path.Combine(path,"src/main/AndroidManifest.xml");
            var doc=XDocument.Load(file);
            XNamespace android="http://schemas.android.com/apk/res/android";
            foreach(var name in new[]{"INTERNET","RECORD_AUDIO","CHANGE_WIFI_MULTICAST_STATE","ACCESS_WIFI_STATE"})
            {
                string value="android.permission."+name;
                if(!System.Linq.Enumerable.Any(doc.Root.Elements("uses-permission"),e=>(string)e.Attribute(android+"name")==value))
                    doc.Root.AddFirst(new XElement("uses-permission",new XAttribute(android+"name",value)));
            }
            var app=doc.Root.Element("application");
            if(app!=null && !System.Linq.Enumerable.Any(app.Elements("meta-data"),e=>(string)e.Attribute(android+"name")=="unityplayer.SkipPermissionsDialog"))
                app.Add(new XElement("meta-data",new XAttribute(android+"name","unityplayer.SkipPermissionsDialog"),new XAttribute(android+"value","true")));
            doc.Save(file);
        }
    }
}
#endif
