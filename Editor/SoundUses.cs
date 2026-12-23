using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Kinan.SoundSmith.Editor
{
    /// <summary>Answers "who plays this Sound, and when?" by reading scenes, prefabs and assets. Nothing is written.</summary>
    [InitializeOnLoad]
    internal static class SoundUses
    {
        internal sealed class Use
        {
            internal string sound, who, place, how, asset;
            internal Object target;
        }
        const string EmitterScript="4e7a4aafdbef9204ba7eb9f7db3a94fa";
        const long LargestScene=64L<<20;
        static readonly Dictionary<string,(Hash128 hash,List<Use> uses)> files=new Dictionary<string,(Hash128,List<Use>)>();
        static readonly Dictionary<Type,bool> relevant=new Dictionary<Type,bool>();
        static ILookup<string,Use> index;
        static List<Use> saved;
        static string openScenes;
        internal static event Action Changed;

        static SoundUses()
        {
            void Stale()
            {
                // Objects come and go constantly while a game runs. Keep the picture from Edit Mode.
                if(EditorApplication.isPlayingOrWillChangePlaymode || index==null) return;
                index=null;
                Changed?.Invoke();
            }
            EditorApplication.projectChanged+=()=>{ saved=null; Stale(); };
            EditorApplication.hierarchyChanged+=Stale;
            Undo.undoRedoPerformed+=Stale;
            Undo.postprocessModifications+=changes=>{
                if(changes.Any(c=>c.currentValue?.target is AudioEmitter)) EditorApplication.delayCall+=Stale;
                return changes;
            };
        }
        internal static IReadOnlyList<Use> Of(Sound sound)
        {
            if(!sound) return Array.Empty<Use>();
            index??=Read().ToLookup(u=>u.sound);
            return index[Guid(sound)].ToList();
        }
        static string Guid(Object asset) => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));

        static IEnumerable<Use> Read()
        {
            var sounds=new Dictionary<string,string>();
            foreach(string guid in AssetDatabase.FindAssets("t:"+typeof(Sound).FullName)) sounds[AssetDatabase.GUIDToAssetPath(guid)]=guid;
            var result=new List<Use>();
            var open=new HashSet<string>();
            // Scene edits are frequent and only need the open scenes. Files are read again when files change.
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                var scene=SceneManager.GetSceneAt(i);
                if(!scene.isLoaded) continue;
                open.Add(scene.path);
                string place=string.IsNullOrEmpty(scene.name)?"Unsaved scene":scene.name;
                Inspect(scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MonoBehaviour>(true)),place,scene.path,result);
            }
            string key=string.Join("|",open);
            if(saved==null || key!=openScenes)
            {
                saved=ReadFiles(sounds,open);
                openScenes=key;
            }
            result.AddRange(saved);
            return result;
        }
        static List<Use> ReadFiles(Dictionary<string,string> sounds,HashSet<string> open)
        {
            var result=new List<Use>();
            foreach(string path in AssetDatabase.GetAllAssetPaths())
            {
                if(!path.StartsWith("Assets/",StringComparison.Ordinal) || open.Contains(path)) continue;
                bool scene=path.EndsWith(".unity",StringComparison.OrdinalIgnoreCase);
                bool prefab=path.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase);
                if((!scene && !prefab && !path.EndsWith(".asset",StringComparison.OrdinalIgnoreCase)) || sounds.ContainsKey(path)) continue;
                var used=AssetDatabase.GetDependencies(path,false).Where(sounds.ContainsKey).ToArray();
                if(used.Length==0) { files.Remove(path); continue; }
                // A Sound's own Play as setting is part of the description, so it belongs in the key.
                var hash=Hash128.Compute(string.Concat(used.Append(path).Select(p=>AssetDatabase.GetAssetDependencyHash(p).ToString())));
                if(!files.TryGetValue(path,out var known) || known.hash!=hash || (!scene && known.uses.Any(u=>!u.target)))
                {
                    var uses=new List<Use>();
                    string place=Path.GetFileNameWithoutExtension(path)+(prefab?" prefab":"");
                    if(scene) ReadScene(path,place,used.Select(p=>sounds[p]).ToHashSet(),uses);
                    else if(!prefab) Inspect(AssetDatabase.LoadAllAssetsAtPath(path).OfType<ScriptableObject>(),place,path,uses);
                    else if(AssetDatabase.LoadAssetAtPath<GameObject>(path) is { } root && root)
                        Inspect(root.GetComponentsInChildren<MonoBehaviour>(true),place,path,uses);
                    files[path]=known=(hash,uses);
                }
                result.AddRange(known.uses);
            }
            return result;
        }

        internal static string Describe(PlayWhen when,string tag,bool is3D,bool own)
        {
            string text=when switch {
                PlayWhen.Collision=>"when something hits it", PlayWhen.Trigger=>"when something enters its trigger",
                PlayWhen.Called=>"when called", _=>"when it appears" };
            if((when==PlayWhen.Collision || when==PlayWhen.Trigger) && !string.IsNullOrEmpty(tag)) text+=" ("+tag+")";
            return text+(is3D?"  •  3D":"  •  2D")+(own?"  •  own voice":"");
        }
        static string Trail(Transform t)
        {
            string path=t.name;
            while(t=t.parent) path=t.name+" / "+path;
            return path;
        }
        // Most scripts have no field that could hold a Sound or call an emitter. Decide once per type.
        static bool CanRefer(Type type)
        {
            if(relevant.TryGetValue(type,out bool known)) return known;
            return relevant[type]=Fields(type,0);
        }
        static bool Fields(Type type,int depth)
        {
            const System.Reflection.BindingFlags own=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.DeclaredOnly;
            for(var t=type;t!=null && t!=typeof(object) && t!=typeof(MonoBehaviour) && t!=typeof(ScriptableObject);t=t.BaseType)
                foreach(var field in t.GetFields(own))
                    if(field.IsDefined(typeof(SerializeReference),false) || Holds(field.FieldType,depth)) return true;
            return false;
        }
        static bool Holds(Type type,int depth)
        {
            if(type.IsArray) return Holds(type.GetElementType(),depth);
            if(type.IsGenericType && type.GetGenericTypeDefinition()==typeof(List<>)) return Holds(type.GetGenericArguments()[0],depth);
            if(typeof(Object).IsAssignableFrom(type)) return type.IsAssignableFrom(typeof(Sound));
            if(typeof(UnityEngine.Events.UnityEventBase).IsAssignableFrom(type)) return true;
            // Unity itself stops at this depth.
            return depth<10 && !type.IsPrimitive && !type.IsEnum && type!=typeof(string) && type.IsSerializable && Fields(type,depth+1);
        }
        static string EmitterText(AudioEmitter e) => Describe(e.StartsWhen,e.onlyTag,e.Is3D,e.voice==EmitterVoice.Own);
        // Look through serialized fields, so any script with a Sound field shows up, not only emitters.
        static void Inspect(IEnumerable<Object> objects,string place,string asset,List<Use> result)
        {
            var calls=new List<(AudioEmitter emitter,string by)>();
            var emitters=new List<(AudioEmitter emitter,Use use)>();
            foreach(var o in objects)
            {
                if(!o || o is Sound) continue;
                if(o is AudioEmitter plain)
                {
                    if(!plain.sound) continue;
                    var played=new Use{sound=Guid(plain.sound),who=Trail(plain.transform),place=place,asset=asset,target=plain.gameObject,how=EmitterText(plain)};
                    emitters.Add((plain,played));
                    result.Add(played);
                    continue;
                }
                if(!CanRefer(o.GetType())) continue;
                var component=o as Component;
                string who=component?Trail(component.transform):o.name;
                using var data=new SerializedObject(o);
                var p=data.GetIterator();
                bool enter=true;
                while(p.NextVisible(enter))
                {
                    enter=p.propertyType==SerializedPropertyType.Generic;
                    if(p.propertyType!=SerializedPropertyType.ObjectReference) continue;
                    var value=p.objectReferenceValue;
                    if(value is AudioEmitter called && p.name=="m_Target")
                    {
                        string name=p.propertyPath.Split('.')[0];
                        calls.Add((called,who+" ("+ObjectNames.NicifyVariableName(name.StartsWith("m_",StringComparison.Ordinal)?name.Substring(2):name)+")"));
                    }
                    if(!(value is Sound sound)) continue;
                    var use=new Use{sound=Guid(sound),who=who,place=place,asset=asset,target=component?component.gameObject:o};
                    if(o is SoundCatalog)
                    {
                        var id=data.FindProperty(p.propertyPath.Substring(0,p.propertyPath.LastIndexOf('.'))+".id");
                        use.how="network event"+(id==null?"":"  •  ID "+id.intValue);
                    }
                    else use.how="from its "+ObjectNames.NicifyVariableName(o.GetType().Name)+" script  •  "+p.displayName;
                    result.Add(use);
                }
            }
            if(calls.Count==0) return;
            var byEmitter=emitters.ToDictionary(e=>e.emitter,e=>e.use);
            foreach(var (emitter,by) in calls)
                if(byEmitter.TryGetValue(emitter,out var use)) use.how+="  •  played by "+by;
        }

        // Scenes that are not open are read as text. Opening them just to look would disturb the user's work.
        static void ReadScene(string path,string place,HashSet<string> sounds,List<Use> result)
        {
            string text=new FileInfo(path).Length>LargestScene?"":File.ReadAllText(path);
            if(!text.StartsWith("%YAML",StringComparison.Ordinal))
            {
                foreach(string sound in sounds) result.Add(new Use{sound=sound,who="Open the scene to see the object",place=place,asset=path,how="in this scene"});
                return;
            }
            int before=result.Count;
            result.AddRange(Parse(text,sounds,place,path));
            foreach(string sound in sounds)
                if(!result.Skip(before).Any(u=>u.sound==sound))
                    result.Add(new Use{sound=sound,who="Open the scene to see the object",place=place,asset=path,how="in this scene"});
        }
        static readonly Regex Header=new Regex(@"^--- !u!(\d+) &(-?\d+)",RegexOptions.Multiline|RegexOptions.Compiled);
        static readonly Regex Reference=new Regex(@"guid: ([0-9a-f]{32})",RegexOptions.Compiled);
        internal static List<Use> Parse(string text,HashSet<string> sounds,string place,string path)
        {
            var names=new Dictionary<string,string>();
            var parents=new Dictionary<string,(string go,string father)>();
            var transforms=new Dictionary<string,string>();
            var blocks=new List<(string type,string body)>();
            string Value(string body,string pattern) { var m=Regex.Match(body,pattern,RegexOptions.Multiline); return m.Success?m.Groups[1].Value.Trim():""; }
            var headers=Header.Matches(text);
            for(int i=0;i<headers.Count;i++)
            {
                int start=headers[i].Index, end=i+1<headers.Count?headers[i+1].Index:text.Length;
                string type=headers[i].Groups[1].Value, id=headers[i].Groups[2].Value;
                if(type!="1" && type!="4" && type!="224" && type!="114" && type!="1001") continue;
                string body=text.Substring(start,end-start);
                if(type=="1") names[id]=Value(body,@"^  m_Name: (.*)$");
                else if(type=="4" || type=="224")
                {
                    string go=Value(body,@"^  m_GameObject: \{fileID: (-?\d+)");
                    parents[id]=(go,Value(body,@"^  m_Father: \{fileID: (-?\d+)"));
                    transforms[go]=id;
                }
                else blocks.Add((type,body));
            }
            string Where(string go)
            {
                names.TryGetValue(go,out string trail);
                if(string.IsNullOrEmpty(trail)) trail="Object";
                if(!transforms.TryGetValue(go,out string t)) return trail;
                for(int depth=0;depth<64 && parents.TryGetValue(t,out var node) && parents.TryGetValue(node.father,out var up);depth++)
                {
                    if(names.TryGetValue(up.go,out string name)) trail=name+" / "+trail;
                    t=node.father;
                }
                return trail;
            }
            var result=new List<Use>();
            foreach(var (type,body) in blocks)
                foreach(string sound in Reference.Matches(body).Cast<Match>().Select(m=>m.Groups[1].Value).Where(sounds.Contains).Distinct())
                {
                    var use=new Use{sound=sound,place=place,asset=path};
                    if(type=="1001")
                    {
                        string name=Value(body,@"propertyPath: m_Name\s+value: (.*)$");
                        use.who=name!=""?name:Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(Value(body,@"m_SourcePrefab: \{fileID: -?\d+, guid: ([0-9a-f]{32})")));
                        use.how="set on this copy of a prefab";
                        result.Add(use);
                        continue;
                    }
                    use.who=Where(Value(body,@"^  m_GameObject: \{fileID: (-?\d+)"));
                    if(body.Contains(EmitterScript))
                    {
                        int Number(string field,int missing) => int.TryParse(Value(body,"^  "+field+@": (-?\d+)"),out int n)?n:missing;
                        var when=(PlayWhen)Number("playWhen",0);
                        if(when==PlayWhen.Enabled && Number("playOnEnable",1)==0) when=PlayWhen.Called;
                        var space=(EmitterPlayAs)Number("playAs",0);
                        var own=AssetDatabase.LoadAssetAtPath<Sound>(AssetDatabase.GUIDToAssetPath(sound));
                        bool is3D=Number("spatial",1)!=0 && space!=EmitterPlayAs.TwoD &&
                            (space==EmitterPlayAs.ThreeD || !own || (own.playAs==PlayAs.ThreeD && own.spatialBlend>0));
                        use.how=Describe(when,Value(body,"^  onlyTag: (.*)$"),is3D,Number("voice",0)==(int)EmitterVoice.Own);
                    }
                    else
                    {
                        string script=Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(Value(body,@"^  m_Script: \{fileID: -?\d+, guid: ([0-9a-f]{32})")));
                        use.how="from its "+ObjectNames.NicifyVariableName(script)+" script";
                    }
                    result.Add(use);
                }
            return result;
        }

        internal static void Show(Use use)
        {
            if(!use.target && use.asset.EndsWith(".unity",StringComparison.OrdinalIgnoreCase))
            {
                var file=AssetDatabase.LoadAssetAtPath<Object>(use.asset);
                if(EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { EditorGUIUtility.PingObject(file); return; }
                var scene=EditorSceneManager.OpenScene(use.asset);
                use.target=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true))
                    .FirstOrDefault(t=>Trail(t)==use.who)?.gameObject;
                if(!use.target) { EditorGUIUtility.PingObject(file); return; }
            }
            if(!use.target) return;
            Selection.activeObject=use.target;
            EditorGUIUtility.PingObject(use.target);
        }
    }
}
