[CmdletBinding()]
param(
    [string]$BaseRef
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path $PSScriptRoot -Parent

Push-Location $repository
try {
    $xmlFiles = @(
        Get-ChildItem -Path 'src', 'tests', 'samples' -Recurse -File -Include *.csproj, Directory.Build.props |
            Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
            Sort-Object FullName
    )

    if ($xmlFiles.Count -eq 0) {
        throw 'Nenhum arquivo .csproj ou Directory.Build.props encontrado.'
    }

    $graph = @{}
    foreach ($file in $xmlFiles) {
        try {
            [xml]$xml = Get-Content -LiteralPath $file.FullName -Raw
        } catch {
            throw "XML inválido em $($file.FullName): $($_.Exception.Message)"
        }

        if ($file.Extension -eq '.csproj' -and $file.FullName.StartsWith((Join-Path $repository 'src'), [StringComparison]::OrdinalIgnoreCase)) {
            $projectPath = [IO.Path]::GetFullPath($file.FullName)
            $refs = @()
            foreach ($node in $xml.SelectNodes('//ProjectReference/@Include')) {
                if ($node.Value) {
                    $refs += [IO.Path]::GetFullPath((Join-Path $file.DirectoryName $node.Value))
                }
            }
            $graph[$projectPath] = $refs
        }
    }

    $state = @{}
    function Test-Cycle {
        param([string]$Node)
        $current = $state[$Node]
        if ($current -eq 1) { throw "Referência circular detectada envolvendo: $Node" }
        if ($current -eq 2) { return }
        $state[$Node] = 1
        foreach ($dep in $graph[$Node]) {
            if ($graph.ContainsKey($dep)) {
                Test-Cycle -Node $dep
            }
        }
        $state[$Node] = 2
    }

    foreach ($node in $graph.Keys) {
        Test-Cycle -Node $node
    }
    Write-Host "[PREFLIGHT] $($xmlFiles.Count) arquivos XML validados; $($graph.Count) projetos em src/ sem ciclos."

    & git diff --check
    if ($LASTEXITCODE -ne 0) {
        throw 'git diff --check encontrou erros de espaço em branco ou marcadores de conflito.'
    }

    $resolvedBase = $null
    if ($BaseRef) {
        & git rev-parse --verify $BaseRef 2>$null | Out-Null
        if ($LASTEXITCODE -eq 0) {
            $resolvedBase = $BaseRef
        }
    }

    if ($resolvedBase) {
        $range = "$resolvedBase...HEAD"
        & git diff --check $range
        if ($LASTEXITCODE -ne 0) {
            throw "git diff --check falhou no intervalo $range."
        }
        Write-Host "[PREFLIGHT] git diff --check aprovado para $range."

        $addedSrcFiles = @(
            & git diff --name-only --diff-filter=A $range -- 'src/*.cs' 'src/**/*.cs' |
                Where-Object { $_ -and (Test-Path -LiteralPath $_) }
        )
        if ($LASTEXITCODE -ne 0) {
            throw "Falha ao listar arquivos adicionados em $range."
        }

        if ($addedSrcFiles.Count -gt 0) {
            & dotnet restore src/Softprime.Framework.All.sln
            if ($LASTEXITCODE -ne 0) { throw 'Falha no restore para validação de formatação.' }

            & dotnet format src/Softprime.Framework.All.sln --verify-no-changes --no-restore --include @addedSrcFiles
            if ($LASTEXITCODE -ne 0) {
                throw "dotnet format encontrou divergências nos arquivos adicionados: $($addedSrcFiles -join ', ')"
            }
            Write-Host "[PREFLIGHT] dotnet format aprovado para $($addedSrcFiles.Count) arquivo(s) C# adicionado(s)."
        }
    }
} finally {
    Pop-Location
}
