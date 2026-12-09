package com.fahim.personalos.ui.theme

import androidx.compose.ui.graphics.Color

// Shared Signature Pastel Accents
val CoralAccent = Color(0xFFE6927E)
val CoralInnerRow = Color(0xFFDD8773)
val CoralInk = Color(0xFF161719)

val MintAccent = Color(0xFF97D8C8)
val MintInk = Color(0xFF161719)

val SkyAccent = Color(0xFFA8C7FA)
val SkyInk = Color(0xFF161719)

val PrimaryBlue = Color(0xFF2563EB)
val DangerRed = Color(0xFFDC2626)

data class PersonalOSPalette(
    val isDark: Boolean,
    val canvas: Color,
    val dotGrid: Color,
    val surfaceCard: Color,
    val surfaceElevated: Color,
    val surfacePill: Color,
    val borderSubtle: Color,
    val borderStrong: Color,
    val textPrimary: Color,
    val textSecondary: Color,
    val textMuted: Color,
    val coralAccent: Color,
    val coralInnerRow: Color,
    val coralInk: Color,
    val mintAccent: Color,
    val mintInk: Color,
    val skyAccent: Color,
    val skyInk: Color,
    val coralText: Color,
    val mintText: Color,
    val skyText: Color,
    val fabBackground: Color,
    val fabForeground: Color,
    val activeChipBorder: Color,
    val hatchedFill: Color,
    val hatchedStripe: Color,
    val dangerText: Color
)

val DarkPalette = PersonalOSPalette(
    isDark = true,
    canvas = Color(0xFF131416),
    dotGrid = Color(0xFF26282E),
    surfaceCard = Color(0xFF1D1F22),
    surfaceElevated = Color(0xFF26292E),
    surfacePill = Color(0xFF2B2E34),
    borderSubtle = Color(0xFF2E3239),
    borderStrong = Color(0xFF444954),
    textPrimary = Color(0xFFF8FAFC),
    textSecondary = Color(0xFFB4BAC6),
    textMuted = Color(0xFF8C93A0),
    coralAccent = CoralAccent,
    coralInnerRow = CoralInnerRow,
    coralInk = CoralInk,
    mintAccent = MintAccent,
    mintInk = MintInk,
    skyAccent = SkyAccent,
    skyInk = SkyInk,
    coralText = Color(0xFFF09D8A),
    mintText = Color(0xFF97D8C8),
    skyText = Color(0xFFA8C7FA),
    fabBackground = Color(0xFFFFFFFF),
    fabForeground = Color(0xFF141517),
    activeChipBorder = Color(0xFFFFFFFF),
    hatchedFill = Color(0xFF6A6D75),
    hatchedStripe = Color(0xFF838790),
    dangerText = Color(0xFFF87171)
)

val LightPalette = PersonalOSPalette(
    isDark = false,
    canvas = Color(0xFFF4F6FA),
    dotGrid = Color(0xFFD5DCE8),
    surfaceCard = Color(0xFFFFFFFF),
    surfaceElevated = Color(0xFFF8FAFC),
    surfacePill = Color(0xFFEDF1F7),
    borderSubtle = Color(0xFFDCE3EE),
    borderStrong = Color(0xFFB6C2D2),
    textPrimary = Color(0xFF0F172A),
    textSecondary = Color(0xFF475569),
    textMuted = Color(0xFF64748B),
    coralAccent = CoralAccent,
    coralInnerRow = CoralInnerRow,
    coralInk = CoralInk,
    mintAccent = MintAccent,
    mintInk = MintInk,
    skyAccent = SkyAccent,
    skyInk = SkyInk,
    coralText = Color(0xFFC2412D),
    mintText = Color(0xFF0F766E),
    skyText = Color(0xFF1D4ED8),
    fabBackground = Color(0xFF172554),
    fabForeground = Color(0xFFFFFFFF),
    activeChipBorder = Color(0xFF0F172A),
    hatchedFill = Color(0xFFCBD5E1),
    hatchedStripe = Color(0xFF94A3B8),
    dangerText = Color(0xFFDC2626)
)
