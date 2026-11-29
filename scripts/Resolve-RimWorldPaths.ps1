function Get-SteamLibrariesCrossPlatform {
    <#
    .SYNOPSIS
        Enumerates local Steam library root paths on Windows, Linux, and macOS.
    #>
    [CmdletBinding()]
    param()

    $steamRoots = [System.Collections.Generic.List[string]]::new()
    $isUnix = $IsLinux -or $IsMacOS

    if ($isUnix) {
        $unixCandidates = @(
            (Join-Path $HOME '.var/app/com.valvesoftware.Steam/.local/share/Steam'),
            (Join-Path $HOME '.var/app/com.valvesoftware.Steam/data/Steam'),
            (Join-Path $HOME '.local/share/Steam'),
            (Join-Path $HOME '.steam/steam'),
            (Join-Path $HOME 'Library/Application Support/Steam')
        )
        foreach ($cand in $unixCandidates) {
            if ((Test-Path -LiteralPath $cand) -and ($steamRoots -notcontains $cand)) {
                $steamRoots.Add($cand)
            }
        }
    }
    else {
        $regChecks = @(
            @{ Path = 'HKCU:\Software\Valve\Steam'; Name = 'SteamPath' },
            @{ Path = 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam'; Name = 'InstallPath' },
            @{ Path = 'HKLM:\SOFTWARE\Valve\Steam'; Name = 'InstallPath' }
        )
        foreach ($reg in $regChecks) {
            if (Test-Path -LiteralPath $reg.Path) {
                try {
                    $val = (Get-ItemProperty -LiteralPath $reg.Path -Name $reg.Name -ErrorAction SilentlyContinue).($reg.Name)
                    if ($val) {
                        $normalized = $val.Replace('/', '\').TrimEnd('\')
                        if ((Test-Path -LiteralPath $normalized) -and ($steamRoots -notcontains $normalized)) {
                            $steamRoots.Add($normalized)
                        }
                    }
                }
                catch {
                    # Ignore inaccessible registry keys and continue probing remaining candidates
                }
            }
        }
        if (${env:ProgramFiles(x86)}) {
            $defaultSteam = Join-Path ${env:ProgramFiles(x86)} 'Steam'
            if ((Test-Path -LiteralPath $defaultSteam) -and ($steamRoots -notcontains $defaultSteam)) {
                $steamRoots.Add($defaultSteam)
            }
        }
    }

    $libraries = [System.Collections.Generic.List[string]]::new()
    foreach ($root in $steamRoots) {
        if ($libraries -notcontains $root) {
            $libraries.Add($root)
        }
        $vdfPath = Join-Path (Join-Path $root 'steamapps') 'libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdfPath) {
            $vdfContent = Get-Content -LiteralPath $vdfPath -Raw -ErrorAction SilentlyContinue
            if ($vdfContent) {
                $matches = [regex]::Matches($vdfContent, '"path"\s+"([^"]+)"')
                foreach ($m in $matches) {
                    $rawPath = $m.Groups[1].Value.Replace('\\', '\')
                    if ($isUnix) {
                        $libPath = $rawPath.Replace('\', '/').TrimEnd('/')
                    }
                    else {
                        $libPath = $rawPath.Replace('/', '\').TrimEnd('\')
                    }
                    if ((Test-Path -LiteralPath $libPath) -and ($libraries -notcontains $libPath)) {
                        $libraries.Add($libPath)
                    }
                }
            }
        }
    }

    return $libraries.ToArray()
}

function Resolve-RimWorldPaths {
    <#
    .SYNOPSIS
        Resolves RimWorld install, Mods, and Harmony 1.7 assembly paths via explicit args, env vars, or Steam auto-detection.
    #>
    [CmdletBinding()]
    param(
        [string]$ExplicitRimWorldPath,
        [string]$ExplicitModsDir,
        [string]$ExplicitHarmonyPath
    )

    $isUnix = $IsLinux -or $IsMacOS
    $libraries = @(Get-SteamLibrariesCrossPlatform)

    $rimWorldDir = $null
    if ($ExplicitRimWorldPath) {
        $rimWorldDir = $ExplicitRimWorldPath
    }
    elseif ($env:RIMWORLD_DIR) {
        $rimWorldDir = $env:RIMWORLD_DIR
    }
    else {
        foreach ($lib in $libraries) {
            $candidate = [System.IO.Path]::Combine($lib, 'steamapps', 'common', 'RimWorld')
            if ((Test-Path -LiteralPath $candidate) -and (Test-Path -LiteralPath ([System.IO.Path]::Combine($candidate, 'Mods')))) {
                $rimWorldDir = $candidate
                break
            }
        }
        if (-not $rimWorldDir) {
            if ($isUnix) {
                $rimWorldDir = [System.IO.Path]::Combine($HOME, '.local', 'share', 'Steam', 'steamapps', 'common', 'RimWorld')
            }
            else {
                $baseSteam = if (${env:ProgramFiles(x86)}) { Join-Path ${env:ProgramFiles(x86)} 'Steam' } else { 'C:\Program Files (x86)\Steam' }
                $rimWorldDir = [System.IO.Path]::Combine($baseSteam, 'steamapps', 'common', 'RimWorld')
            }
        }
    }

    $modsDir = $null
    if ($ExplicitModsDir) {
        $modsDir = $ExplicitModsDir
    }
    elseif ($env:RIMWORLD_MODS_DIR) {
        $modsDir = $env:RIMWORLD_MODS_DIR
    }
    else {
        $modsDir = Join-Path $rimWorldDir 'Mods'
    }

    $harmonyDll = $null
    if ($ExplicitHarmonyPath) {
        $harmonyDll = $ExplicitHarmonyPath
    }
    elseif ($env:HARMONY_PATH) {
        $harmonyDll = $env:HARMONY_PATH
    }
    else {
        foreach ($lib in $libraries) {
            $candidate = [System.IO.Path]::Combine($lib, 'steamapps', 'workshop', 'content', '294100', '2009463077', '1.7', 'Assemblies', '0Harmony.dll')
            if (Test-Path -LiteralPath $candidate) {
                $harmonyDll = $candidate
                break
            }
        }
        if (-not $harmonyDll) {
            if ($isUnix) {
                $harmonyDll = [System.IO.Path]::Combine($HOME, '.local', 'share', 'Steam', 'steamapps', 'workshop', 'content', '294100', '2009463077', '1.7', 'Assemblies', '0Harmony.dll')
            }
            else {
                $baseSteam = if (${env:ProgramFiles(x86)}) { Join-Path ${env:ProgramFiles(x86)} 'Steam' } else { 'C:\Program Files (x86)\Steam' }
                $harmonyDll = [System.IO.Path]::Combine($baseSteam, 'steamapps', 'workshop', 'content', '294100', '2009463077', '1.7', 'Assemblies', '0Harmony.dll')
            }
        }
    }

    return [pscustomobject]@{
        RimWorldDir = $rimWorldDir
        ModsDir     = $modsDir
        HarmonyDll  = $harmonyDll
    }
}
