using System;
using System.IO;
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace WorldApartClearScreen
{
    internal static class IconTexture
    {
        private static Texture2D _button;
        private static Texture2D _cursor;
        private static bool _buttonTried;
        private static bool _cursorTried;

        public static Texture2D Button
        {
            get
            {
                if (!_buttonTried)
                {
                    _buttonTried = true;
                    _button = Load("WorldApartClearScreen.Assets.eye_button.png");
                }
                return _button;
            }
        }

        public static Texture2D Cursor
        {
            get
            {
                if (!_cursorTried)
                {
                    _cursorTried = true;
                    _cursor = Load("WorldApartClearScreen.Assets.cursor.png");
                }
                return _cursor;
            }
        }

        private static Texture2D Load(string resourceName)
        {
            try
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                    {
                        Plugin.Warn("[IconTexture] 找不到内嵌资源: " + resourceName);
                        return null;
                    }

                    var bytes = new byte[stream.Length];
                    int offset = 0;
                    while (offset < bytes.Length)
                    {
                        int read = stream.Read(bytes, offset, bytes.Length - offset);
                        if (read <= 0) break;
                        offset += read;
                    }

                    if (offset != bytes.Length)
                    {
                        Plugin.Warn("[IconTexture] 资源读取不完整: " + resourceName);
                        return null;
                    }

                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    bool ok = ImageConversion.LoadImage(texture, new Il2CppStructArray<byte>(bytes), false);
                    if (!ok)
                    {
                        UnityEngine.Object.Destroy(texture);
                        Plugin.Warn("[IconTexture] LoadImage 失败: " + resourceName);
                        return null;
                    }

                    texture.hideFlags = HideFlags.HideAndDontSave;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    texture.filterMode = FilterMode.Bilinear;
                    return texture;
                }
            }
            catch (Exception ex)
            {
                Plugin.Warn("[IconTexture] 加载失败: " + ex.Message);
                return null;
            }
        }
    }
}
