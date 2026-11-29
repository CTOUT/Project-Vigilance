# scripts/generate-expedition-icons.ps1
# Generates 128x128 RGBA32 RimWorld item textures for Project Vigilance expedition claim items.
# Adheres to RimWorld orthographic 2.5D item aesthetic, bold dark outlines, and transparent backgrounds.

Add-Type -AssemblyName System.Drawing

$outputDir = Join-Path $PSScriptRoot "..\Geoscape\1.7\Textures\ProjectVigilance\Geoscape\Items\Expedition"
if (-not (Test-Path $outputDir)) {
    New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
}

function New-Canvas([int]$w, [int]$h) {
    $bmp = New-Object System.Drawing.Bitmap($w, $h, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    return @{ Bitmap = $bmp; Graphics = $g }
}

function Save-Canvas($canvas, [string]$fileName) {
    $path = Join-Path $outputDir $fileName
    $canvas.Bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $canvas.Graphics.Dispose()
    $canvas.Bitmap.Dispose()
    Write-Host "Generated: $path"
}

function New-Pt([float]$x, [float]$y) {
    return New-Object System.Drawing.PointF($x, $y)
}

function Draw-GroundShadow($g, [float]$cx, [float]$cy, [float]$rx, [float]$ry) {
    $shadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(72, 18, 20, 24))
    $g.FillEllipse($shadowBrush, $cx - $rx, $cy - $ry, $rx * 2, $ry * 2)
    $shadowBrush.Dispose()
}

# ==============================================================================
# 1. Colony Beacon (Geoscape_ColonyBeacon) - Spacer Orbital-Link Transponder
# ==============================================================================
function Generate-ColonyBeacon {
    $c = New-Canvas 128 128
    $g = $c.Graphics

    $outline    = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 32, 36, 44), 3.0)
    $outline.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $outlineThin = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 32, 36, 44), 2.0)
    $outlineThin.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $bHullLight = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 228, 234, 240))
    $bHullMid   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 174, 184, 196))
    $bHullDark  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 92, 102, 116))
    $bGold      = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 224, 176, 68))
    $bGoldDark  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 168, 122, 36))
    $bCyanGlow  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(70, 56, 220, 248))
    $bCyanCore  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 64, 226, 250))
    $bCyanHot   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 210, 250, 255))

    Draw-GroundShadow $g 64 108 38 11

    # Tripod stabilizer legs (back-left, back-right, front-center)
    $legLeft = [System.Drawing.PointF[]]@(
        (New-Pt 52 80), (New-Pt 44 82), (New-Pt 26 105), (New-Pt 36 108), (New-Pt 54 88)
    )
    $legRight = [System.Drawing.PointF[]]@(
        (New-Pt 76 80), (New-Pt 84 82), (New-Pt 102 105), (New-Pt 92 108), (New-Pt 74 88)
    )
    $legCenter = [System.Drawing.PointF[]]@(
        (New-Pt 59 86), (New-Pt 69 86), (New-Pt 71 112), (New-Pt 57 112)
    )

    $g.FillPolygon($bHullDark, $legLeft)
    $g.DrawPolygon($outline, $legLeft)
    $g.FillPolygon($bHullDark, $legRight)
    $g.DrawPolygon($outline, $legRight)

    # Foot pads
    $g.FillRectangle($bHullMid, 22, 103, 16, 7)
    $g.DrawRectangle($outlineThin, 22, 103, 16, 7)
    $g.FillRectangle($bHullMid, 90, 103, 16, 7)
    $g.DrawRectangle($outlineThin, 90, 103, 16, 7)

    # Lower armored chassis
    $basePoly = [System.Drawing.PointF[]]@(
        (New-Pt 44 62), (New-Pt 84 62), (New-Pt 90 78), (New-Pt 80 92), (New-Pt 48 92), (New-Pt 38 78)
    )
    $g.FillPolygon($bHullMid, $basePoly)

    # Left highlight facet on chassis
    $baseHi = [System.Drawing.PointF[]]@(
        (New-Pt 44 62), (New-Pt 64 62), (New-Pt 64 92), (New-Pt 48 92), (New-Pt 38 78)
    )
    $g.FillPolygon($bHullLight, $baseHi)
    $g.DrawPolygon($outline, $basePoly)

    # Front stabilizer leg over base
    $g.FillPolygon($bHullMid, $legCenter)
    $g.DrawPolygon($outline, $legCenter)
    $g.FillRectangle($bHullLight, 54, 109, 20, 7)
    $g.DrawRectangle($outlineThin, 54, 109, 20, 7)

    # Cyan status band on chassis
    $g.FillRectangle($bHullDark, 46, 72, 36, 10)
    $g.FillRectangle($bCyanCore, 49, 74, 30, 6)
    $g.FillRectangle($bCyanHot, 52, 75, 12, 3)
    $g.DrawRectangle($outlineThin, 46, 72, 36, 10)

    # Upper gold orbital uplink dish collar
    $g.FillEllipse($bGoldDark, 38, 42, 52, 22)
    $g.FillEllipse($bGold, 41, 40, 46, 18)
    $g.DrawEllipse($outline, 38, 42, 52, 22)

    # Dish interior & emitter mast
    $g.FillEllipse($bHullDark, 48, 45, 32, 11)
    $g.DrawEllipse($outlineThin, 48, 45, 32, 11)

    $mast = [System.Drawing.PointF[]]@(
        (New-Pt 61 18), (New-Pt 67 18), (New-Pt 69 51), (New-Pt 59 51)
    )
    $g.FillPolygon($bHullLight, $mast)
    $g.DrawPolygon($outlineThin, $mast)

    # Orbital transceiver beacon tip + glow halo
    $g.FillEllipse($bCyanGlow, 48, 4, 32, 32)
    $g.FillEllipse($bCyanCore, 56, 12, 16, 16)
    $g.FillEllipse($bCyanHot, 60, 15, 7, 7)
    $g.DrawEllipse($outlineThin, 56, 12, 16, 16)

    # Side telemetry fins
    $finL = [System.Drawing.PointF[]]@( (New-Pt 44 64), (New-Pt 32 56), (New-Pt 34 72), (New-Pt 41 74) )
    $finR = [System.Drawing.PointF[]]@( (New-Pt 84 64), (New-Pt 96 56), (New-Pt 94 72), (New-Pt 87 74) )
    $g.FillPolygon($bGold, $finL)
    $g.DrawPolygon($outlineThin, $finL)
    $g.FillPolygon($bGoldDark, $finR)
    $g.DrawPolygon($outlineThin, $finR)

    foreach ($obj in @($outline, $outlineThin, $bHullLight, $bHullMid, $bHullDark, $bGold, $bGoldDark, $bCyanGlow, $bCyanCore, $bCyanHot)) {
        $obj.Dispose()
    }
    Save-Canvas $c "ColonyBeacon.png"
}

# ==============================================================================
# 2. Colony Claim Marker (Geoscape_ClaimMarker) - Industrial Survey Marker
# ==============================================================================
function Generate-ClaimMarker {
    $c = New-Canvas 128 128
    $g = $c.Graphics

    $outline     = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 34, 34, 34), 3.0)
    $outline.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $outlineThin = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 34, 34, 34), 2.0)
    $outlineThin.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $bSteelLight = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 196, 202, 208))
    $bSteelMid   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 134, 140, 148))
    $bSteelDark  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 76, 82, 88))
    $bOrange     = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 232, 104, 32))
    $bOrangeHi   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 250, 152, 68))
    $bYellow     = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 234, 190, 44))
    $bHazardBlk  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 42, 42, 44))
    $bLens       = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 92, 178, 212))
    $bLensHi     = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 214, 244, 255))

    Draw-GroundShadow $g 62 110 34 10

    # Ground anchor baseplate + driven steel stake
    $g.FillEllipse($bSteelDark, 38, 98, 48, 16)
    $g.DrawEllipse($outline, 38, 98, 48, 16)
    $g.FillEllipse($bSteelMid, 44, 96, 36, 11)
    $g.DrawEllipse($outlineThin, 44, 96, 36, 11)

    # Side support struts
    $strutL = [System.Drawing.PointF[]]@( (New-Pt 52 76), (New-Pt 44 102), (New-Pt 50 104), (New-Pt 57 78) )
    $strutR = [System.Drawing.PointF[]]@( (New-Pt 72 76), (New-Pt 80 102), (New-Pt 74 104), (New-Pt 67 78) )
    $g.FillPolygon($bSteelMid, $strutL)
    $g.DrawPolygon($outlineThin, $strutL)
    $g.FillPolygon($bSteelDark, $strutR)
    $g.DrawPolygon($outlineThin, $strutR)

    # Vertical industrial survey mast
    $g.FillRectangle($bSteelMid, 56, 20, 12, 84)
    $g.FillRectangle($bSteelLight, 57, 20, 5, 84)
    $g.DrawRectangle($outline, 56, 20, 12, 84)

    # High-vis surveyor pennant flag mounted on upper mast
    $flagPoly = [System.Drawing.PointF[]]@(
        (New-Pt 68 20), (New-Pt 110 32), (New-Pt 68 46)
    )
    $flagHi = [System.Drawing.PointF[]]@(
        (New-Pt 68 20), (New-Pt 104 31), (New-Pt 68 33)
    )
    $g.FillPolygon($bOrange, $flagPoly)
    $g.FillPolygon($bOrangeHi, $flagHi)
    $g.DrawPolygon($outline, $flagPoly)

    # White reflector stripe on flag
    $flagStripe = [System.Drawing.PointF[]]@(
        (New-Pt 77 25), (New-Pt 83 27), (New-Pt 83 39), (New-Pt 77 41)
    )
    $g.FillPolygon($bSteelLight, $flagStripe)

    # Rugged industrial survey housing box (mid-mast)
    $g.FillRectangle($bSteelMid, 42, 52, 40, 30)
    $g.FillRectangle($bSteelLight, 43, 53, 18, 28)
    $g.DrawRectangle($outline, 42, 52, 40, 30)

    # Hazard stripe band at bottom of housing
    $g.FillRectangle($bYellow, 44, 72, 36, 8)
    foreach ($sx in @(46, 56, 66, 74)) {
        $stripe = [System.Drawing.PointF[]]@(
            (New-Pt $sx 80), (New-Pt ($sx + 4) 72), (New-Pt ($sx + 8) 72), (New-Pt ($sx + 4) 80)
        )
        $g.FillPolygon($bHazardBlk, $stripe)
    }
    $g.DrawRectangle($outlineThin, 44, 72, 36, 8)

    # Optical survey prism lens on housing
    $g.FillEllipse($bSteelDark, 52, 55, 20, 15)
    $g.FillEllipse($bLens, 55, 57, 14, 11)
    $g.FillEllipse($bLensHi, 58, 59, 5, 4)
    $g.DrawEllipse($outlineThin, 52, 55, 20, 15)

    # Cap nut at top of mast
    $g.FillEllipse($bOrange, 54, 13, 16, 10)
    $g.DrawEllipse($outlineThin, 54, 13, 16, 10)

    foreach ($obj in @($outline, $outlineThin, $bSteelLight, $bSteelMid, $bSteelDark, $bOrange, $bOrangeHi, $bYellow, $bHazardBlk, $bLens, $bLensHi)) {
        $obj.Dispose()
    }
    Save-Canvas $c "ClaimMarker.png"
}

# ==============================================================================
# 3. Tribal Claim Standard (Geoscape_ClaimStandard) - Carved Totem Standard
# ==============================================================================
function Generate-ClaimStandard {
    $c = New-Canvas 128 128
    $g = $c.Graphics

    $outline     = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 42, 30, 22), 3.0)
    $outline.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $outlineThin = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 42, 30, 22), 2.0)
    $outlineThin.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $bWoodLight  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 174, 120, 68))
    $bWoodMid    = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 134, 86, 44))
    $bWoodDark   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 92, 56, 28))
    $bClothRed   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 178, 52, 44))
    $bClothHi    = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 208, 76, 62))
    $bOchre      = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 226, 184, 96))
    $bBone       = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 232, 224, 204))
    $bLeather    = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 108, 66, 36))
    $bFeatherTip = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 58, 48, 44))

    Draw-GroundShadow $g 64 111 32 9

    # Stone cairn base holding the totem pole
    $stoneL = [System.Drawing.PointF[]]@( (New-Pt 40 109), (New-Pt 46 98), (New-Pt 60 100), (New-Pt 58 112) )
    $stoneR = [System.Drawing.PointF[]]@( (New-Pt 66 100), (New-Pt 80 98), (New-Pt 88 109), (New-Pt 68 112) )
    $bStoneMid  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 132, 128, 122))
    $bStoneDark = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 96, 92, 88))
    $g.FillPolygon($bStoneMid, $stoneL)
    $g.DrawPolygon($outlineThin, $stoneL)
    $g.FillPolygon($bStoneDark, $stoneR)
    $g.DrawPolygon($outlineThin, $stoneR)

    # Central carved hardwood staff (behind hanging banner)
    $g.FillRectangle($bWoodMid, 58, 16, 12, 96)
    $g.FillRectangle($bWoodLight, 59, 16, 5, 96)
    $g.DrawRectangle($outline, 58, 16, 12, 96)

    # Woven crimson tribal banner hanging down front of crossbar
    $banner = [System.Drawing.PointF[]]@(
        (New-Pt 42 42), (New-Pt 86 42), (New-Pt 84 84), (New-Pt 64 95), (New-Pt 44 84)
    )
    $bannerHi = [System.Drawing.PointF[]]@(
        (New-Pt 42 42), (New-Pt 64 42), (New-Pt 64 95), (New-Pt 44 84)
    )
    $g.FillPolygon($bClothRed, $banner)
    $g.FillPolygon($bClothHi, $bannerHi)
    $g.DrawPolygon($outline, $banner)

    # Ochre tribal diamond emblem on banner
    $diamond = [System.Drawing.PointF[]]@(
        (New-Pt 64 52), (New-Pt 77 67), (New-Pt 64 82), (New-Pt 51 67)
    )
    $diamondIn = [System.Drawing.PointF[]]@(
        (New-Pt 64 59), (New-Pt 70 67), (New-Pt 64 75), (New-Pt 58 67)
    )
    $g.FillPolygon($bOchre, $diamond)
    $g.DrawPolygon($outlineThin, $diamond)
    $g.FillPolygon($bClothRed, $diamondIn)

    # Horizontal carved crossbar
    $g.FillRectangle($bWoodMid, 28, 36, 72, 10)
    $g.FillRectangle($bWoodLight, 29, 37, 70, 4)
    $g.DrawRectangle($outline, 28, 36, 72, 10)

    # Leather lashing at crossbar joint
    $g.FillRectangle($bLeather, 55, 34, 18, 14)
    $g.DrawRectangle($outlineThin, 55, 34, 18, 14)
    $g.DrawLine($outlineThin, 56, 35, 72, 47)
    $g.DrawLine($outlineThin, 72, 35, 56, 47)

    # Hanging feathers from crossbar ends
    foreach ($fx in @(34, 94)) {
        $feather = [System.Drawing.PointF[]]@(
            (New-Pt $fx 46), (New-Pt ($fx - 5) 60), (New-Pt $fx 72), (New-Pt ($fx + 5) 60)
        )
        $tip = [System.Drawing.PointF[]]@(
            (New-Pt ($fx - 3) 64), (New-Pt $fx 72), (New-Pt ($fx + 3) 64)
        )
        $g.FillPolygon($bBone, $feather)
        $g.FillPolygon($bFeatherTip, $tip)
        $g.DrawPolygon($outlineThin, $feather)
    }

    # Carved horned totem crest at top of pole
    $hornL = [System.Drawing.PointF[]]@( (New-Pt 56 26), (New-Pt 38 14), (New-Pt 44 28), (New-Pt 56 32) )
    $hornR = [System.Drawing.PointF[]]@( (New-Pt 72 26), (New-Pt 90 14), (New-Pt 84 28), (New-Pt 72 32) )
    $g.FillPolygon($bBone, $hornL)
    $g.DrawPolygon($outlineThin, $hornL)
    $g.FillPolygon($bBone, $hornR)
    $g.DrawPolygon($outlineThin, $hornR)

    # Carved totem mask face
    $mask = [System.Drawing.PointF[]]@(
        (New-Pt 52 16), (New-Pt 76 16), (New-Pt 74 34), (New-Pt 64 38), (New-Pt 54 34)
    )
    $g.FillPolygon($bWoodLight, $mask)
    $g.DrawPolygon($outline, $mask)
    # Eyes
    $g.FillEllipse($bOchre, 56, 22, 6, 5)
    $g.FillEllipse($bOchre, 66, 22, 6, 5)
    $g.DrawEllipse($outlineThin, 56, 22, 6, 5)
    $g.DrawEllipse($outlineThin, 66, 22, 6, 5)

    foreach ($obj in @($outline, $outlineThin, $bWoodLight, $bWoodMid, $bWoodDark, $bClothRed, $bClothHi, $bOchre, $bBone, $bLeather, $bFeatherTip, $bStoneMid, $bStoneDark)) {
        $obj.Dispose()
    }
    Save-Canvas $c "ClaimStandard.png"
}

Generate-ColonyBeacon
Generate-ClaimMarker
Generate-ClaimStandard
Write-Host "All expedition item textures generated successfully."
