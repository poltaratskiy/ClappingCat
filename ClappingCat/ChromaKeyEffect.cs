using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ClappingCat
{
    /// <summary>
    /// Makes the green background of the video transparent. The HLSL is compiled on first use
    /// with d3dcompiler_47.dll, which ships with Windows 10/11, so neither fxc nor the Windows SDK is needed.
    /// </summary>
    internal sealed class ChromaKeyEffect : ShaderEffect
    {
        private static PixelShader _shader;

        public static readonly DependencyProperty InputProperty =
            RegisterPixelShaderSamplerProperty("Input", typeof(ChromaKeyEffect), 0);

        public static readonly DependencyProperty ThresholdProperty =
            DependencyProperty.Register("Threshold", typeof(double), typeof(ChromaKeyEffect),
                new UIPropertyMetadata(0.08, PixelShaderConstantCallback(0)));

        public static readonly DependencyProperty SoftnessProperty =
            DependencyProperty.Register("Softness", typeof(double), typeof(ChromaKeyEffect),
                new UIPropertyMetadata(0.12, PixelShaderConstantCallback(1)));

        public ChromaKeyEffect()
        {
            PixelShader = GetShader();
            UpdateShaderValue(InputProperty);
            UpdateShaderValue(ThresholdProperty);
            UpdateShaderValue(SoftnessProperty);
        }

        public Brush Input
        {
            get => (Brush)GetValue(InputProperty);
            set => SetValue(InputProperty, value);
        }

        public double Threshold
        {
            get => (double)GetValue(ThresholdProperty);
            set => SetValue(ThresholdProperty, value);
        }

        public double Softness
        {
            get => (double)GetValue(SoftnessProperty);
            set => SetValue(SoftnessProperty, value);
        }

        private static PixelShader GetShader()
        {
            if (_shader != null)
                return _shader;

            byte[] source;
            using (var stream = typeof(ChromaKeyEffect).Assembly.GetManifestResourceStream("ClappingCat.ChromaKey.hlsl"))
            using (var ms = new MemoryStream())
            {
                stream.CopyTo(ms);
                source = ms.ToArray();
            }

            byte[] bytecode = Compile(source, "main", "ps_2_0");
            var shader = new PixelShader();
            shader.SetStreamSource(new MemoryStream(bytecode));
            _shader = shader;
            return shader;
        }

        // ---- d3dcompiler_47 interop ----

        [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ID3DBlob
        {
            [PreserveSig] IntPtr GetBufferPointer();
            [PreserveSig] UIntPtr GetBufferSize();
        }

        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern int D3DCompile(
            byte[] srcData, UIntPtr srcDataSize, string sourceName,
            IntPtr defines, IntPtr include, string entryPoint, string target,
            uint flags1, uint flags2, out ID3DBlob code, out ID3DBlob errorMsgs);

        private const uint D3DCOMPILE_OPTIMIZATION_LEVEL3 = 1 << 15;

        private static byte[] Compile(byte[] source, string entry, string target)
        {
            int hr = D3DCompile(source, (UIntPtr)source.Length, "ChromaKey.hlsl",
                IntPtr.Zero, IntPtr.Zero, entry, target,
                D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, out ID3DBlob code, out ID3DBlob errors);

            try
            {
                if (hr < 0 || code == null)
                {
                    string message = errors != null ? ReadString(errors) : $"HRESULT 0x{hr:X8}";
                    throw new InvalidOperationException("Chroma key shader failed to compile: " + message);
                }
                return ReadBytes(code);
            }
            finally
            {
                if (code != null) Marshal.ReleaseComObject(code);
                if (errors != null) Marshal.ReleaseComObject(errors);
            }
        }

        private static byte[] ReadBytes(ID3DBlob blob)
        {
            var size = (int)blob.GetBufferSize();
            var bytes = new byte[size];
            Marshal.Copy(blob.GetBufferPointer(), bytes, 0, size);
            return bytes;
        }

        private static string ReadString(ID3DBlob blob) =>
            Marshal.PtrToStringAnsi(blob.GetBufferPointer(), (int)blob.GetBufferSize());
    }
}
