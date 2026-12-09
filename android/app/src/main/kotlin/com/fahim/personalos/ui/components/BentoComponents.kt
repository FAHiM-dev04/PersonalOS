package com.fahim.personalos.ui.components

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Assessment
import androidx.compose.material.icons.outlined.DarkMode
import androidx.compose.material.icons.outlined.LightMode
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material.icons.rounded.Add
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.drawscope.clipPath
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fahim.personalos.ui.theme.CoralAccent
import com.fahim.personalos.ui.theme.LocalPersonalOSPalette

@Composable
fun DotGridBackground(
    modifier: Modifier = Modifier,
    content: @Composable BoxScope.() -> Unit
) {
    val palette = LocalPersonalOSPalette.current
    Box(
        modifier = modifier
            .fillMaxSize()
            .background(palette.canvas)
    ) {
        Canvas(modifier = Modifier.fillMaxSize()) {
            val stepPx = 22.dp.toPx()
            val radiusPx = 1.15.dp.toPx()
            var y = stepPx / 2f
            while (y < size.height) {
                var x = stepPx / 2f
                while (x < size.width) {
                    drawCircle(
                        color = palette.dotGrid,
                        radius = radiusPx,
                        center = Offset(x, y)
                    )
                    x += stepPx
                }
                y += stepPx
            }
        }
        content()
    }
}

@Composable
fun BentoCard(
    modifier: Modifier = Modifier,
    padding: Dp = 18.dp,
    onClick: (() -> Unit)? = null,
    content: @Composable ColumnScope.() -> Unit
) {
    val palette = LocalPersonalOSPalette.current
    val base = modifier
        .clip(RoundedCornerShape(20.dp))
        .background(palette.surfaceCard)
        .border(1.dp, palette.borderSubtle, RoundedCornerShape(20.dp))
        .let { if (onClick != null) it.clickable(onClick = onClick) else it }
        .padding(padding)
    Column(modifier = base, content = content)
}

@Composable
fun PastelCard(
    background: Color,
    modifier: Modifier = Modifier,
    padding: Dp = 18.dp,
    onClick: (() -> Unit)? = null,
    content: @Composable ColumnScope.() -> Unit
) {
    val base = modifier
        .clip(RoundedCornerShape(20.dp))
        .background(background)
        .let { if (onClick != null) it.clickable(onClick = onClick) else it }
        .padding(padding)
    Column(modifier = base, content = content)
}

@Composable
fun WhiteCircleFab(
    onClick: () -> Unit,
    size: Dp = 38.dp,
    contentDescription: String = "Add"
) {
    val palette = LocalPersonalOSPalette.current
    Box(
        modifier = Modifier
            .size(size)
            .clip(CircleShape)
            .background(palette.fabBackground)
            .clickable(onClick = onClick),
        contentAlignment = Alignment.Center
    ) {
        Icon(
            imageVector = Icons.Rounded.Add,
            contentDescription = contentDescription,
            tint = palette.fabForeground,
            modifier = Modifier.size(20.dp)
        )
    }
}

@Composable
fun FilterPillChip(
    label: String,
    selected: Boolean,
    onClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    val palette = LocalPersonalOSPalette.current
    val borderColor = if (selected) palette.activeChipBorder else palette.borderSubtle
    val bgColor = if (selected) palette.surfaceElevated else palette.surfaceCard
    Box(
        modifier = modifier
            .clip(RoundedCornerShape(18.dp))
            .background(bgColor)
            .border(if (selected) 1.5.dp else 1.dp, borderColor, RoundedCornerShape(18.dp))
            .clickable(onClick = onClick)
            .padding(horizontal = 16.dp, vertical = 8.dp),
        contentAlignment = Alignment.Center
    ) {
        Text(
            text = label,
            style = MaterialTheme.typography.labelLarge,
            color = if (selected) palette.textPrimary else palette.textSecondary
        )
    }
}

@Composable
fun CapsuleTabStrip(
    tabs: List<String>,
    selectedIndex: Int,
    onSelect: (Int) -> Unit,
    modifier: Modifier = Modifier
) {
    Row(
        modifier = modifier
            .fillMaxWidth()
            .horizontalScroll(rememberScrollState())
            .padding(vertical = 2.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp)
    ) {
        tabs.forEachIndexed { index, title ->
            FilterPillChip(
                label = title,
                selected = index == selectedIndex,
                onClick = { onSelect(index) }
            )
        }
    }
}

data class DailyBarData(
    val shortLabel: String,
    val percent: Int,
    val isToday: Boolean
)

/**
 * Signature 7-day diagonal hatched bar chart matching the PersonalOS reference design.
 */
@Composable
fun HatchedHabitBarsChart(
    bars: List<DailyBarData>,
    modifier: Modifier = Modifier
) {
    val palette = LocalPersonalOSPalette.current
    Row(
        modifier = modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.SpaceBetween,
        verticalAlignment = Alignment.Bottom
    ) {
        bars.forEach { bar ->
            val fraction = (bar.percent.coerceIn(0, 100) / 100f).coerceAtLeast(0.08f)
            Column(
                horizontalAlignment = Alignment.CenterHorizontally,
                modifier = Modifier.weight(1f)
            ) {
                Text(
                    text = "${bar.percent}%",
                    style = MaterialTheme.typography.labelSmall,
                    color = palette.textSecondary
                )
                Spacer(Modifier.height(6.dp))
                Box(
                    modifier = Modifier.height(74.dp),
                    contentAlignment = Alignment.BottomCenter
                ) {
                    Canvas(
                        modifier = Modifier
                            .width(20.dp)
                            .fillMaxHeight(fraction)
                    ) {
                        val radius = 6.dp.toPx()
                        if (bar.isToday) {
                            drawRoundRect(
                                color = palette.fabBackground,
                                topLeft = Offset.Zero,
                                size = size,
                                cornerRadius = CornerRadius(radius, radius)
                            )
                        } else {
                            val path = Path().apply {
                                addRoundRect(
                                    androidx.compose.ui.geometry.RoundRect(
                                        0f, 0f, size.width, size.height, radius, radius
                                    )
                                )
                            }
                            clipPath(path) {
                                drawRect(color = palette.hatchedFill, size = size)
                                val step = 7.dp.toPx()
                                var startX = -size.height
                                while (startX < size.width + size.height) {
                                    drawLine(
                                        color = palette.hatchedStripe,
                                        start = Offset(startX, size.height),
                                        end = Offset(startX + size.height, 0f),
                                        strokeWidth = 2.2.dp.toPx()
                                    )
                                    startX += step
                                }
                            }
                        }
                    }
                }
                Spacer(Modifier.height(6.dp))
                Text(
                    text = bar.shortLabel,
                    style = MaterialTheme.typography.labelSmall,
                    color = if (bar.isToday) palette.textPrimary else palette.textSecondary
                )
            }
        }
    }
}

@Composable
fun PersonalOsTopBar(
    timerStatusText: String,
    isTimerRunning: Boolean,
    onTimerClick: () -> Unit,
    onThemeToggle: () -> Unit,
    onReportsClick: () -> Unit,
    onSettingsClick: () -> Unit
) {
    val palette = LocalPersonalOSPalette.current
    Surface(
        color = palette.surfaceCard,
        shape = RoundedCornerShape(18.dp),
        border = BorderStroke(1.dp, palette.borderSubtle),
        modifier = Modifier
            .fillMaxWidth()
            .padding(horizontal = 14.dp, vertical = 10.dp)
    ) {
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 14.dp, vertical = 9.dp),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween
        ) {
            // Signature P° Brand Mark
            Row(verticalAlignment = Alignment.CenterVertically) {
                Box(modifier = Modifier.size(28.dp)) {
                    Text(
                        text = "P",
                        fontSize = 22.sp,
                        fontWeight = FontWeight.Bold,
                        color = palette.textPrimary,
                        modifier = Modifier.align(Alignment.CenterStart)
                    )
                    Box(
                        modifier = Modifier
                            .size(7.dp)
                            .clip(CircleShape)
                            .background(palette.coralAccent)
                            .align(Alignment.TopEnd)
                            .offset(x = (-2).dp, y = 4.dp)
                    )
                }
                Spacer(Modifier.width(6.dp))
                Text(
                    text = "PersonalOS",
                    style = MaterialTheme.typography.titleMedium,
                    color = palette.textPrimary
                )
            }

            // Live Focus Pill + Quick Controls
            Row(
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(6.dp)
            ) {
                Row(
                    modifier = Modifier
                        .clip(RoundedCornerShape(16.dp))
                        .background(palette.surfacePill)
                        .border(1.dp, palette.borderSubtle, RoundedCornerShape(16.dp))
                        .clickable(onClick = onTimerClick)
                        .padding(horizontal = 10.dp, vertical = 5.dp),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Box(
                        modifier = Modifier
                            .size(7.dp)
                            .clip(CircleShape)
                            .background(if (isTimerRunning) palette.mintAccent else palette.textMuted)
                    )
                    Spacer(Modifier.width(6.dp))
                    Text(
                        text = timerStatusText,
                        style = MaterialTheme.typography.labelMedium,
                        color = palette.textPrimary
                    )
                }

                IconButton(onClick = onThemeToggle, modifier = Modifier.size(34.dp)) {
                    Icon(
                        imageVector = if (palette.isDark) Icons.Outlined.LightMode else Icons.Outlined.DarkMode,
                        contentDescription = "Toggle Theme",
                        tint = palette.textSecondary,
                        modifier = Modifier.size(19.dp)
                    )
                }
                IconButton(onClick = onReportsClick, modifier = Modifier.size(34.dp)) {
                    Icon(
                        imageVector = Icons.Outlined.Assessment,
                        contentDescription = "Reports",
                        tint = palette.textSecondary,
                        modifier = Modifier.size(19.dp)
                    )
                }
                IconButton(onClick = onSettingsClick, modifier = Modifier.size(34.dp)) {
                    Icon(
                        imageVector = Icons.Outlined.Settings,
                        contentDescription = "Settings",
                        tint = palette.textSecondary,
                        modifier = Modifier.size(19.dp)
                    )
                }
            }
        }
    }
}

fun parseColorOrFallback(hex: String, fallback: Color = CoralAccent): Color =
    runCatching { Color(android.graphics.Color.parseColor(hex)) }.getOrDefault(fallback)
