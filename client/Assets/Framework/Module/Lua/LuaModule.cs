using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Properties;
using UnityEngine;
using ZLua;

namespace Sanmon.Module
{
    public class LuaModule: MonoBehaviour
        , IModule
    {
        private bool _isInit = false;

        private static string RootPath 
        {
            get
            {
# if UNITY_EDITOR
                return Path.Combine(Application.dataPath, "../..", "lua");
# else      
                return Path.Combine(Application.streamingAssetsPath, "lua");
# endif    
            }
        }
        
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitZLuaOnStartup()
        {
            LuaAppDomain.Initialize(LoadLuaModule);
        }

        private static string LoadLuaModule(string module)
        {
            var path = Path.Combine(RootPath, module + ".lua");
            var content = File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
            return content;
        }

        public IEnumerable<LuaInfo> GetLuaModule(string workspace)
        {
            var path = Path.Combine(RootPath, workspace);
            
            if (!Directory.Exists(path))
                throw new InvalidPathException(path);
            
            foreach (var file in Directory.EnumerateFiles(path, "*.lua", SearchOption.AllDirectories))
            {
                var relativePath = Path.GetRelativePath(path, file);
                var moduleName = Path.Combine(workspace, Path.ChangeExtension(relativePath, null));
                var fileName = Path.GetFileNameWithoutExtension(file);
            
                var names = LuaAppDomain.GetFunction<Func<string>>(moduleName, "get_export_names").Invoke();
                yield return new LuaInfo(moduleName, fileName, names.Split('\n', StringSplitOptions.RemoveEmptyEntries));
            }  
        }

        int IModule.InitOrder => InitOrderDefine.LUA;

        bool IModule.IsInit => _isInit;

        void IModule.Init()
        {
            _isInit = true;
        }

        void IModule.Deinit()
        {
            _isInit = false;
        }

        void IModule.OnLogicUpdate(float dt)
        {
            
        }
        
        public readonly struct LuaInfo
        {
            public readonly string module;
            public readonly string file;
            public readonly string[] exportNames;

            public LuaInfo(string module, string file, string[] exportNames)
            {
                this.exportNames = exportNames;
                this.module = module;
                this.file = file;
            }

            public override string ToString()
            {
                return $"module: {module}, file: {file}";
            }
        }
    }
}