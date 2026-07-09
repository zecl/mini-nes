namespace MiniNes.Frontend

open System
open Silk.NET.OpenGL

// NativePtr / void* を使うため警告 9（unverifiable IL）を抑止する。
#nowarn "9"

/// MiniNes のフレームバッファ（`Machine.renderToRgba` の RGBA バイト列・256×240）を
/// OpenGL テクスチャに転送し、フルスクリーンクワッドで描画するレンダラ。
///
/// 色形式: `renderToRgba` は 1 ピクセルあたり R,G,B,A の順の byte 4 個（RGBA8）を返す。
/// そのままの並びで GL へ渡せるため PixelFormat.Rgba + UnsignedByte で転送する。
/// Y 軸: OpenGL テクスチャ原点は左下、NES フレームバッファは行 0 が画面最上段。
/// 頂点シェーダで UV の V を反転して整合させる（転送時の行反転は不要）。
type GlRenderer(gl: GL) =

    [<Literal>]
    let NesWidth = 256u

    [<Literal>]
    let NesHeight = 240u

    let vertexSrc =
        """#version 330 core
layout(location = 0) in vec2 aPos;
out vec2 vUv;
void main()
{
    gl_Position = vec4(aPos, 0.0, 1.0);
    // NDC (-1..1) → UV (0..1)。V は反転して行 0 を画面上段に合わせる。
    vUv = vec2((aPos.x + 1.0) * 0.5, (1.0 - aPos.y) * 0.5);
}
"""

    let fragmentSrc =
        """#version 330 core
in vec2 vUv;
out vec4 FragColor;
uniform sampler2D uTex;
void main()
{
    FragColor = texture(uTex, vUv);
}
"""

    // フルスクリーンクワッド（TRIANGLE_STRIP: TL, BL, TR, BR）。位置のみ、UV はシェーダで算出。
    let vertices =
        [| -1.0f
           1.0f // TL
           -1.0f
           -1.0f // BL
           1.0f
           1.0f // TR
           1.0f
           -1.0f |] // BR

    let compileShader (ty: ShaderType) (src: string) : uint32 =
        let shader = gl.CreateShader ty
        gl.ShaderSource(shader, src)
        gl.CompileShader shader

        if gl.GetShader(shader, ShaderParameterName.CompileStatus) = 0 then
            failwithf "シェーダコンパイル失敗 (%A): %s" ty (gl.GetShaderInfoLog shader)

        shader

    // --- シェーダプログラム ---
    let program =
        let vs = compileShader ShaderType.VertexShader vertexSrc
        let fs = compileShader ShaderType.FragmentShader fragmentSrc
        let p = gl.CreateProgram()
        gl.AttachShader(p, vs)
        gl.AttachShader(p, fs)
        gl.LinkProgram p

        if gl.GetProgram(p, ProgramPropertyARB.LinkStatus) = 0 then
            failwithf "シェーダリンク失敗: %s" (gl.GetProgramInfoLog p)

        gl.DetachShader(p, vs)
        gl.DetachShader(p, fs)
        gl.DeleteShader vs
        gl.DeleteShader fs
        p

    // --- VAO / VBO ---
    let vao = gl.GenVertexArray()
    let vbo = gl.GenBuffer()

    // --- テクスチャ ---
    let texture = gl.GenTexture()

    do
        gl.BindVertexArray vao
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo)
        gl.BufferData(BufferTargetARB.ArrayBuffer, ReadOnlySpan<float32> vertices, BufferUsageARB.StaticDraw)

        gl.VertexAttribPointer(
            0u,
            2,
            VertexAttribPointerType.Float,
            false,
            2u * uint32 sizeof<float32>,
            IntPtr.Zero.ToPointer()
        )

        gl.EnableVertexAttribArray 0u

        gl.BindTexture(TextureTarget.Texture2D, texture)
        // ドット感を保つため拡大・縮小とも NEAREST。端は CLAMP。
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, int GLEnum.Nearest)
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, int GLEnum.Nearest)
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, int GLEnum.ClampToEdge)
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, int GLEnum.ClampToEdge)

        // 初期確保（中身は Render の TexSubImage2D で毎フレーム更新）。RGBA ゆえ 1 ピクセル = byte 4 個。
        let empty = Array.zeroCreate<byte> (int NesWidth * int NesHeight * 4)

        gl.TexImage2D(
            TextureTarget.Texture2D,
            0,
            InternalFormat.Rgba8,
            NesWidth,
            NesHeight,
            0,
            PixelFormat.Rgba,
            PixelType.UnsignedByte,
            ReadOnlySpan<byte> empty
        )

    /// フレームバッファ（RGBA 256×240・`Machine.renderToRgba` の戻り値）を描画する。
    member _.Render(frameBuffer: byte[]) =
        gl.ClearColor(0.0f, 0.0f, 0.0f, 1.0f)
        gl.Clear(uint32 ClearBufferMask.ColorBufferBit)

        gl.UseProgram program
        gl.BindVertexArray vao
        gl.ActiveTexture TextureUnit.Texture0
        gl.BindTexture(TextureTarget.Texture2D, texture)

        gl.TexSubImage2D(
            TextureTarget.Texture2D,
            0,
            0,
            0,
            NesWidth,
            NesHeight,
            PixelFormat.Rgba,
            PixelType.UnsignedByte,
            ReadOnlySpan<byte> frameBuffer
        )

        gl.DrawArrays(PrimitiveType.TriangleStrip, 0, 4u)

    /// ウィンドウサイズ変更時にビューポートを更新する。
    member _.Resize(width: int, height: int) =
        gl.Viewport(0, 0, uint32 width, uint32 height)

    interface IDisposable with
        member _.Dispose() =
            gl.DeleteProgram program
            gl.DeleteBuffer vbo
            gl.DeleteVertexArray vao
            gl.DeleteTexture texture
