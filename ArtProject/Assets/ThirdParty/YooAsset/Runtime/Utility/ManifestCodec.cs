using System;

namespace YooAsset
{
    /// <summary>
    /// 资源清单加解密的接入点（本工程对 YooAsset 的改动，原版清单是明文）。
    /// 算法和密钥都不在这里，由外面注入，见 BundleCrypto.InstallManifestCodec。没注入时按明文处理。
    /// </summary>
    public static class ManifestCodec
    {
        public static Func<byte[], byte[]> Encode;
        public static Func<byte[], byte[]> Decode;

        internal static byte[] Encrypt(byte[] data) => data == null || Encode == null ? data : Encode(data);

        internal static byte[] Decrypt(byte[] data) => data == null || Decode == null ? data : Decode(data);
    }
}
