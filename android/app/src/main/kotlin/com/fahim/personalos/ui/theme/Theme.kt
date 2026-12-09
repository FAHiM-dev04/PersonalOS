package com.fahim.personalos.ui.theme

import android.app.Activity
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.platform.LocalView
import androidx.core.view.WindowCompat
import com.fahim.personalos.domain.AppThemeMode

val LocalPersonalOSPalette = staticCompositionLocalOf { DarkPalette }

@Composable
fun PersonalOSTheme(
    themeMode: AppThemeMode = AppThemeMode.Dark,
    content: @Composable () -> Unit
) {
    val useDark = when (themeMode) {
        AppThemeMode.Dark -> true
        AppThemeMode.Light -> false
        AppThemeMode.System -> isSystemInDarkTheme()
    }

    val palette = if (useDark) DarkPalette else LightPalette
    val colorScheme = if (useDark) {
        darkColorScheme(
            primary = PrimaryBlue,
            secondary = CoralAccent,
            tertiary = MintAccent,
            background = palette.canvas,
            surface = palette.surfaceCard,
            surfaceVariant = palette.surfacePill,
            onPrimary = palette.fabForeground,
            onBackground = palette.textPrimary,
            onSurface = palette.textPrimary,
            onSurfaceVariant = palette.textSecondary,
            outline = palette.borderStrong
        )
    } else {
        lightColorScheme(
            primary = PrimaryBlue,
            secondary = CoralAccent,
            tertiary = MintAccent,
            background = palette.canvas,
            surface = palette.surfaceCard,
            surfaceVariant = palette.surfacePill,
            onPrimary = palette.fabForeground,
            onBackground = palette.textPrimary,
            onSurface = palette.textPrimary,
            onSurfaceVariant = palette.textSecondary,
            outline = palette.borderStrong
        )
    }

    val view = LocalView.current
    if (!view.isInEditMode) {
        SideEffect {
            val window = (view.context as? Activity)?.window
            if (window != null) {
                window.statusBarColor = palette.canvas.toArgb()
                window.navigationBarColor = palette.surfaceCard.toArgb()
                WindowCompat.getInsetsController(window, view).apply {
                    isAppearanceLightStatusBars = !useDark
                    isAppearanceLightNavigationBars = !useDark
                }
            }
        }
    }

    CompositionLocalProvider(LocalPersonalOSPalette provides palette) {
        MaterialTheme(
            colorScheme = colorScheme,
            typography = PersonalOSTypography,
            content = content
        )
    }
}
