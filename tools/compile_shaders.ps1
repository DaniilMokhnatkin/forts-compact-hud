# Compiles the WPF pixel shaders (HLSL -> ps_3_0 bytecode) with D3DCompile from d3dcompiler_47.dll,
# which ships with Windows: no SDK and no fxc.exe needed. Build-time tooling only; the .ps files are
# build outputs and are not committed.
#   tools\compile_shaders.ps1                      every setup\app\shaders\*.hlsl -> *.ps next to it
#   tools\compile_shaders.ps1 -OutputDirectory D   the same, written into D
param([string]$SourceDirectory, [string]$OutputDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(-not $SourceDirectory){$SourceDirectory=Join-Path $root 'setup\app\shaders'}
if(-not $OutputDirectory){$OutputDirectory=$SourceDirectory}

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class FortsShaderCompiler {
    [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ID3DBlob {
        [PreserveSig] IntPtr GetBufferPointer();
        [PreserveSig] IntPtr GetBufferSize();
    }
    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
    static extern int D3DCompile(byte[] source, IntPtr size, string name, IntPtr defines, IntPtr include,
        string entry, string target, uint flags1, uint flags2, out ID3DBlob code, out ID3DBlob errors);

    static byte[] Bytes(ID3DBlob blob) {
        var data = new byte[blob.GetBufferSize().ToInt32()];
        Marshal.Copy(blob.GetBufferPointer(), data, 0, data.Length);
        return data;
    }
    // Returns the bytecode or null; messages holds compiler errors and warnings.
    public static byte[] Compile(byte[] source, string name, out string messages) {
        ID3DBlob code, errors;
        const uint OptimizationLevel3 = 1u << 15;
        int result = D3DCompile(source, new IntPtr(source.Length), name, IntPtr.Zero, IntPtr.Zero,
            "main", "ps_3_0", OptimizationLevel3, 0, out code, out errors);
        messages = errors == null ? "" : System.Text.Encoding.Default.GetString(Bytes(errors)).TrimEnd('\0', '\r', '\n');
        byte[] output = result >= 0 && code != null ? Bytes(code) : null;
        if (code != null) Marshal.ReleaseComObject(code);
        if (errors != null) Marshal.ReleaseComObject(errors);
        if (output == null && messages.Length == 0) messages = "D3DCompile failed with HRESULT 0x" + result.ToString("X8");
        return output;
    }
}
'@

$sources=@(Get-ChildItem -LiteralPath $SourceDirectory -Filter '*.hlsl')
if($sources.Count -eq 0){throw "No .hlsl files in $SourceDirectory"}
New-Item -ItemType Directory -Force $OutputDirectory | Out-Null
foreach($file in $sources){
    $messages=''
    $code=[FortsShaderCompiler]::Compile([IO.File]::ReadAllBytes($file.FullName),$file.FullName,[ref]$messages)
    if($null -eq $code){throw "Shader $($file.Name) did not compile:`n$messages"}
    if($messages){Write-Warning $messages}
    $target=Join-Path (Resolve-Path -LiteralPath $OutputDirectory).ProviderPath ($file.BaseName+'.ps')
    [IO.File]::WriteAllBytes($target,$code)
    Write-Output "Compiled $($file.Name) -> $target ($($code.Length) bytes)"
}
