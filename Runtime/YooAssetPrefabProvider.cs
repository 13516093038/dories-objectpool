#if DORIES_YOOASSET_SUPPORT
using System;
using System.Collections.Generic;
using Dories.YooassetSystem.Runtime.AssetLoader;
using UnityEngine;
#if DORIES_UNITASK_SUPPORT
using GameObjectTask = Cysharp.Threading.Tasks.UniTask<UnityEngine.GameObject>;
#else
using GameObjectTask = System.Threading.Tasks.Task<UnityEngine.GameObject>;
#endif

namespace Dories.ObjectPool.Runtime
{
    /// <summary>
    /// 通过 <see cref="AssetLoaderEntity"/> 加载预制体。loader 为空时首次加载从场景里找。
    /// </summary>
    [Serializable]
    public class YooAssetPrefabProvider : IPrefabProvider
    {
        [SerializeField] private AssetLoaderEntity _loader;
        [SerializeField, Tooltip("调用未传包名时使用；留空走 AssetLoaderEntity 的默认包")] private string _packageName;

        public YooAssetPrefabProvider() { }

        public YooAssetPrefabProvider(AssetLoaderEntity loader, string packageName = null)
        {
            _loader = loader;
            _packageName = packageName;
        }

        private AssetLoaderEntity Loader
        {
            get
            {
                if (_loader == null)
                    _loader = UnityEngine.Object.FindObjectOfType<AssetLoaderEntity>();
                if (_loader == null)
                    throw new InvalidOperationException("AssetLoaderEntity not found");
                return _loader;
            }
        }

        // 每个地址持有的引用：一次成功的 LoadAsync 压入一个，Unload 弹出一个释放
        private Dictionary<string, Stack<AssetRef<GameObject>>> _refs;

        public async GameObjectTask LoadAsync(string packageName, string location)
        {
            var package = ResolvePackage(packageName);
            var assetRef = string.IsNullOrEmpty(package)
                ? await Loader.LoadAssetAsync<GameObject>(location)
                : await Loader.LoadAssetAsync<GameObject>(package, location);
            if (assetRef == null)
                return null;

            _refs ??= new Dictionary<string, Stack<AssetRef<GameObject>>>();
            var key = RefKey(package, location);
            if (!_refs.TryGetValue(key, out var stack))
                _refs[key] = stack = new Stack<AssetRef<GameObject>>();
            stack.Push(assetRef);
            return assetRef.Asset;
        }

        public void Unload(string packageName, string location)
        {
            var key = RefKey(ResolvePackage(packageName), location);
            if (_refs == null || !_refs.TryGetValue(key, out var stack))
                return;

            stack.Pop().Dispose();
            if (stack.Count == 0)
                _refs.Remove(key);
        }

        // 调用方传的包名优先，其次 Inspector 配置的包名，都为空走 AssetLoaderEntity 默认包
        private string ResolvePackage(string packageName) => string.IsNullOrEmpty(packageName) ? _packageName : packageName;

        private string RefKey(string package, string location) => package + "|" + location;
    }
}
#endif
