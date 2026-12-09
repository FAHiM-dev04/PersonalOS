package com.fahim.personalos.ui.screens

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.ArrowForward
import androidx.compose.material.icons.outlined.Check
import androidx.compose.material.icons.outlined.NotificationsActive
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fahim.personalos.domain.*
import com.fahim.personalos.ui.PersonalOsUiState
import com.fahim.personalos.ui.PersonalOsViewModel
import com.fahim.personalos.ui.components.*
import com.fahim.personalos.ui.theme.LocalPersonalOSPalette
import java.time.Instant
import java.time.LocalDate
import java.time.LocalDateTime
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.time.format.TextStyle
import java.util.Locale

@Composable
fun DashboardScreen(
    state: PersonalOsUiState,
    vm: PersonalOsViewModel,
    onNavigateTab: (Int) -> Unit,
    onOpenNotes: () -> Unit,
    onOpenAssignments: () -> Unit
) {
    val palette = LocalPersonalOSPalette.current
    val now = remember { LocalDateTime.now() }
    val greeting = when {
        now.hour < 12 -> "Good morning"
        now.hour < 17 -> "Good afternoon"
        else -> "Good evening"
    }

    var showQuickTaskDialog by remember { mutableStateOf(false) }
    var quickTaskDateIso by remember { mutableStateOf(state.todayIso) }

    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = PaddingValues(start = 14.dp, end = 14.dp, bottom = 96.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp)
    ) {
        // Greeting Header
        item {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = 4.dp),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Column {
                    Text(
                        text = "$greeting, ${state.settings.displayName}",
                        style = MaterialTheme.typography.headlineLarge,
                        color = palette.textPrimary
                    )
                    Text(
                        text = now.format(DateTimeFormatter.ofPattern("EEEE, MMM dd · h:mm a", Locale.US)),
                        style = MaterialTheme.typography.labelMedium,
                        color = palette.textSecondary
                    )
                }
                WhiteCircleFab(
                    onClick = {
                        quickTaskDateIso = state.todayIso
                        showQuickTaskDialog = true
                    },
                    contentDescription = "Quick Add Task"
                )
            }
        }

        // Top Bento Duo: Mint Diary + Sky Alerts
        item {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                PastelCard(
                    background = palette.mintAccent,
                    modifier = Modifier.weight(1f),
                    onClick = onOpenNotes
                ) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Text("My Diary", style = MaterialTheme.typography.titleLarge, color = palette.mintInk, fontWeight = FontWeight.Bold)
                            Spacer(Modifier.height(4.dp))
                            Text("${state.notes.size} notes", style = MaterialTheme.typography.labelMedium, color = palette.mintInk.copy(alpha = 0.78f))
                        }
                        Box(
                            modifier = Modifier
                                .size(34.dp)
                                .clip(CircleShape)
                                .border(1.2.dp, palette.mintInk.copy(alpha = 0.25f), CircleShape),
                            contentAlignment = Alignment.Center
                        ) {
                            Icon(Icons.AutoMirrored.Rounded.ArrowForward, contentDescription = null, tint = palette.mintInk, modifier = Modifier.size(17.dp))
                        }
                    }
                }

                PastelCard(
                    background = palette.skyAccent,
                    modifier = Modifier.weight(1f),
                    onClick = onOpenAssignments
                ) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Icon(Icons.Outlined.NotificationsActive, contentDescription = null, tint = palette.skyInk, modifier = Modifier.size(19.dp))
                            Spacer(Modifier.height(4.dp))
                            Text("${state.overdueAssignmentsCount + state.reminders.size} Alerts", style = MaterialTheme.typography.titleLarge, color = palette.skyInk, fontWeight = FontWeight.Bold)
                            Text("${state.overdueAssignmentsCount} overdue", style = MaterialTheme.typography.labelMedium, color = palette.skyInk.copy(alpha = 0.78f))
                        }
                        Box(
                            modifier = Modifier
                                .size(34.dp)
                                .clip(CircleShape)
                                .border(1.2.dp, palette.skyInk.copy(alpha = 0.25f), CircleShape),
                            contentAlignment = Alignment.Center
                        ) {
                            Icon(Icons.AutoMirrored.Rounded.ArrowForward, contentDescription = null, tint = palette.skyInk, modifier = Modifier.size(17.dp))
                        }
                    }
                }
            }
        }

        // Habit Success Rate + Diagonal Hatched 7-Day Bars
        item {
            BentoCard(modifier = Modifier.fillMaxWidth()) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column {
                        Text(
                            text = "${state.habitSuccessRatePercent}%",
                            style = MaterialTheme.typography.displayLarge,
                            color = palette.mintText
                        )
                        Text(
                            text = "Habit success rate",
                            style = MaterialTheme.typography.labelMedium,
                            color = palette.textSecondary
                        )
                    }
                    OutlinedButton(
                        onClick = { onNavigateTab(4) },
                        shape = RoundedCornerShape(16.dp),
                        border = BorderStroke(1.dp, palette.borderStrong)
                    ) {
                        Text("Habits", color = palette.textPrimary, style = MaterialTheme.typography.labelMedium)
                    }
                }
                Spacer(Modifier.height(14.dp))
                HatchedHabitBarsChart(bars = state.weeklyHabitBars)
            }
        }

        // Real-Data Finance & Study Snapshot
        item {
            BentoCard(modifier = Modifier.fillMaxWidth()) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Text("Finance & Study", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                    Text(
                        text = "${state.todayStudyMinutes}m today · ${state.weeklyStudyMinutes}m week",
                        style = MaterialTheme.typography.labelMedium,
                        color = palette.mintText
                    )
                }
                Spacer(Modifier.height(12.dp))
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    Column(
                        modifier = Modifier
                            .weight(1f)
                            .clip(RoundedCornerShape(14.dp))
                            .background(palette.surfacePill)
                            .clickable { onNavigateTab(2) }
                            .padding(12.dp)
                    ) {
                        Text("Balance", style = MaterialTheme.typography.labelSmall, color = palette.textSecondary)
                        Spacer(Modifier.height(2.dp))
                        Text(
                            text = formatMoney(state.lifetimeBalanceMinor, state.settings.currencySymbol),
                            style = MaterialTheme.typography.titleMedium,
                            color = palette.skyText,
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis
                        )
                    }
                    Column(
                        modifier = Modifier
                            .weight(1f)
                            .clip(RoundedCornerShape(14.dp))
                            .background(palette.surfacePill)
                            .clickable { onNavigateTab(2) }
                            .padding(12.dp)
                    ) {
                        Text("Income", style = MaterialTheme.typography.labelSmall, color = palette.textSecondary)
                        Spacer(Modifier.height(2.dp))
                        Text(
                            text = formatMoney(state.monthIncomeMinor, state.settings.currencySymbol),
                            style = MaterialTheme.typography.titleMedium,
                            color = palette.mintText,
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis
                        )
                    }
                    Column(
                        modifier = Modifier
                            .weight(1f)
                            .clip(RoundedCornerShape(14.dp))
                            .background(palette.surfacePill)
                            .clickable { onNavigateTab(2) }
                            .padding(12.dp)
                    ) {
                        Text("Expense", style = MaterialTheme.typography.labelSmall, color = palette.textSecondary)
                        Spacer(Modifier.height(2.dp))
                        Text(
                            text = formatMoney(state.monthExpenseMinor, state.settings.currencySymbol),
                            style = MaterialTheme.typography.titleMedium,
                            color = palette.coralText,
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis
                        )
                    }
                }
            }
        }

        // My Tasks Filter Pills
        item {
            Column {
                Row(
                    modifier = Modifier.fillMaxWidth().padding(horizontal = 4.dp),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Text("My Tasks", style = MaterialTheme.typography.headlineMedium, color = palette.textPrimary)
                    Text(
                        text = "${state.todayTasks.count { it.isCompleted }}/${state.todayTasks.size} today",
                        style = MaterialTheme.typography.labelMedium,
                        color = palette.textSecondary
                    )
                }
                Spacer(Modifier.height(10.dp))
                Row(
                    modifier = Modifier.horizontalScroll(rememberScrollState()),
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    listOf("All", "Academic", "Work", "Health", "Personal").forEach { tag ->
                        FilterPillChip(
                            label = tag,
                            selected = state.selectedDashboardFilter == tag,
                            onClick = { vm.selectDashboardFilter(tag) }
                        )
                    }
                }
            }
        }

        // Signature Warm Coral "Today" Card
        item {
            PastelCard(background = palette.coralAccent, modifier = Modifier.fillMaxWidth()) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Text("Today", style = MaterialTheme.typography.headlineMedium, color = palette.coralInk)
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Text(
                            text = "+  ${state.todayTasks.count { it.isCompleted }}/${state.todayTasks.size}",
                            style = MaterialTheme.typography.labelLarge,
                            color = palette.coralInk,
                            modifier = Modifier.clickable {
                                quickTaskDateIso = state.todayIso
                                showQuickTaskDialog = true
                            }
                        )
                    }
                }
                Spacer(Modifier.height(10.dp))
                if (state.todayTasks.isEmpty()) {
                    Text(
                        text = "No tasks scheduled for today. Tap + to plan your day.",
                        style = MaterialTheme.typography.bodyMedium,
                        color = palette.coralInk.copy(alpha = 0.78f)
                    )
                } else {
                    Column(verticalArrangement = Arrangement.spacedBy(7.dp)) {
                        state.todayTasks.forEach { task ->
                            Row(
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .clip(RoundedCornerShape(12.dp))
                                    .background(palette.coralInnerRow)
                                    .clickable { vm.toggleTask(task) }
                                    .padding(horizontal = 12.dp, vertical = 10.dp),
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Box(
                                    modifier = Modifier
                                        .size(20.dp)
                                        .clip(CircleShape)
                                        .border(1.5.dp, palette.coralInk, CircleShape),
                                    contentAlignment = Alignment.Center
                                ) {
                                    if (task.isCompleted) {
                                        Icon(Icons.Outlined.Check, contentDescription = null, tint = palette.coralInk, modifier = Modifier.size(13.dp))
                                    }
                                }
                                Spacer(Modifier.width(10.dp))
                                Text(
                                    text = task.title,
                                    style = MaterialTheme.typography.bodyLarge,
                                    color = palette.coralInk.copy(alpha = if (task.isCompleted) 0.6f else 1f),
                                    textDecoration = if (task.isCompleted) TextDecoration.LineThrough else TextDecoration.None,
                                    modifier = Modifier.weight(1f),
                                    maxLines = 1,
                                    overflow = TextOverflow.Ellipsis
                                )
                                Text(
                                    text = task.categoryTag,
                                    style = MaterialTheme.typography.labelSmall,
                                    color = palette.coralInk.copy(alpha = 0.75f)
                                )
                            }
                        }
                    }
                }
            }
        }

        // Dark Charcoal "Tomorrow" Card
        item {
            BentoCard(modifier = Modifier.fillMaxWidth()) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Text("Tomorrow", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                    Text(
                        text = "+  ${state.tomorrowTasks.count { it.isCompleted }}/${state.tomorrowTasks.size}",
                        style = MaterialTheme.typography.labelLarge,
                        color = palette.textSecondary,
                        modifier = Modifier.clickable {
                            quickTaskDateIso = state.tomorrowIso
                            showQuickTaskDialog = true
                        }
                    )
                }
                Spacer(Modifier.height(10.dp))
                if (state.tomorrowTasks.isEmpty()) {
                    Text("Nothing queued for tomorrow yet.", style = MaterialTheme.typography.bodyMedium, color = palette.textSecondary)
                } else {
                    Column(verticalArrangement = Arrangement.spacedBy(7.dp)) {
                        state.tomorrowTasks.forEach { task ->
                            Row(
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .clip(RoundedCornerShape(12.dp))
                                    .background(palette.surfacePill)
                                    .clickable { vm.toggleTask(task) }
                                    .padding(horizontal = 12.dp, vertical = 10.dp),
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Box(
                                    modifier = Modifier
                                        .size(20.dp)
                                        .clip(CircleShape)
                                        .border(1.5.dp, palette.textSecondary, CircleShape),
                                    contentAlignment = Alignment.Center
                                ) {
                                    if (task.isCompleted) {
                                        Icon(Icons.Outlined.Check, contentDescription = null, tint = palette.mintText, modifier = Modifier.size(13.dp))
                                    }
                                }
                                Spacer(Modifier.width(10.dp))
                                Text(
                                    text = task.title,
                                    style = MaterialTheme.typography.bodyLarge,
                                    color = palette.textPrimary,
                                    modifier = Modifier.weight(1f),
                                    maxLines = 1,
                                    overflow = TextOverflow.Ellipsis
                                )
                                Text(task.categoryTag, style = MaterialTheme.typography.labelSmall, color = palette.textSecondary)
                            }
                        }
                    }
                }
            }
        }

        // Calendar 7-Day Strip & Day Timeline
        item {
            val today = LocalDate.now()
            val weekStart = today.minusDays((today.dayOfWeek.value % 7).toLong())
            val selectedIso = state.selectedCalendarDate.toString()
            val dayTasks = state.tasks.filter { it.scheduledDateIso == selectedIso }
            val dayAssignments = state.assignments.filter {
                Instant.ofEpochMilli(it.dueAtUtcMillis).atZone(ZoneId.systemDefault()).toLocalDate() == state.selectedCalendarDate
            }

            BentoCard(modifier = Modifier.fillMaxWidth()) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Text("Calendar", style = MaterialTheme.typography.headlineMedium, color = palette.textPrimary)
                    WhiteCircleFab(
                        size = 34.dp,
                        onClick = {
                            quickTaskDateIso = selectedIso
                            showQuickTaskDialog = true
                        }
                    )
                }
                Spacer(Modifier.height(12.dp))
                Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                    (0..6).forEach { offset ->
                        val d = weekStart.plusDays(offset.toLong())
                        val isSelected = d == state.selectedCalendarDate
                        Column(
                            horizontalAlignment = Alignment.CenterHorizontally,
                            modifier = Modifier
                                .weight(1f)
                                .clip(RoundedCornerShape(10.dp))
                                .clickable { vm.selectCalendarDate(d) }
                                .padding(vertical = 4.dp)
                        ) {
                            Text(
                                text = d.dayOfWeek.getDisplayName(TextStyle.SHORT, Locale.US),
                                style = MaterialTheme.typography.labelSmall,
                                color = palette.textSecondary
                            )
                            Text(
                                text = d.dayOfMonth.toString(),
                                style = MaterialTheme.typography.titleMedium,
                                color = palette.textPrimary
                            )
                            Spacer(Modifier.height(4.dp))
                            Box(
                                modifier = Modifier
                                    .width(20.dp)
                                    .height(2.5.dp)
                                    .background(if (isSelected) palette.fabBackground else androidx.compose.ui.graphics.Color.Transparent)
                            )
                        }
                    }
                }
                Spacer(Modifier.height(12.dp))
                if (dayTasks.isEmpty() && dayAssignments.isEmpty()) {
                    Text("No scheduled blocks for ${state.selectedCalendarDate}.", style = MaterialTheme.typography.bodyMedium, color = palette.textSecondary)
                } else {
                    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        dayTasks.forEachIndexed { idx, task ->
                            val highlight = idx == 0 && !task.isCompleted
                            Row(
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .clip(RoundedCornerShape(14.dp))
                                    .background(if (highlight) palette.coralAccent else palette.surfacePill)
                                    .padding(12.dp),
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Text(
                                    text = task.startTimeText,
                                    style = MaterialTheme.typography.labelMedium,
                                    color = if (highlight) palette.coralInk else palette.textSecondary,
                                    modifier = Modifier.width(56.dp)
                                )
                                Column(modifier = Modifier.weight(1f)) {
                                    Text(
                                        text = task.title,
                                        style = MaterialTheme.typography.titleMedium,
                                        color = if (highlight) palette.coralInk else palette.textPrimary
                                    )
                                    Text(
                                        text = task.categoryTag,
                                        style = MaterialTheme.typography.labelSmall,
                                        color = if (highlight) palette.coralInk.copy(alpha = 0.78f) else palette.textSecondary
                                    )
                                }
                            }
                        }
                        dayAssignments.forEach { a ->
                            Row(
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .clip(RoundedCornerShape(14.dp))
                                    .background(palette.surfacePill)
                                    .padding(12.dp),
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Text("Due", style = MaterialTheme.typography.labelMedium, color = palette.coralText, modifier = Modifier.width(56.dp))
                                Text(a.title, style = MaterialTheme.typography.titleMedium, color = palette.textPrimary)
                            }
                        }
                    }
                }
            }
        }
    }

    if (showQuickTaskDialog) {
        QuickAddTaskDialog(
            initialDateIso = quickTaskDateIso,
            onDismiss = { showQuickTaskDialog = false },
            onSave = { title, category, time ->
                vm.saveTask(
                    PlannerTask(
                        title = title,
                        categoryTag = category,
                        scheduledDateIso = quickTaskDateIso,
                        startTimeText = time,
                        colorHex = when (category) {
                            "Academic" -> "#A8C7FA"
                            "Health" -> "#97D8C8"
                            else -> "#E6927E"
                        }
                    )
                )
                showQuickTaskDialog = false
            }
        )
    }
}

@Composable
fun QuickAddTaskDialog(
    initialDateIso: String,
    onDismiss: () -> Unit,
    onSave: (title: String, category: String, time: String) -> Unit
) {
    val palette = LocalPersonalOSPalette.current
    var title by remember { mutableStateOf("") }
    var category by remember { mutableStateOf("Academic") }
    var time by remember { mutableStateOf("09:00") }

    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = palette.surfaceCard,
        titleContentColor = palette.textPrimary,
        textContentColor = palette.textPrimary,
        title = { Text("Quick Task ($initialDateIso)") },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                OutlinedTextField(
                    value = title,
                    onValueChange = { title = it },
                    label = { Text("Task title") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
                Row(
                    modifier = Modifier.horizontalScroll(rememberScrollState()),
                    horizontalArrangement = Arrangement.spacedBy(6.dp)
                ) {
                    listOf("Academic", "Work", "Health", "Personal").forEach { tag ->
                        FilterPillChip(label = tag, selected = category == tag, onClick = { category = tag })
                    }
                }
                OutlinedTextField(
                    value = time,
                    onValueChange = { time = it },
                    label = { Text("Time (HH:mm)") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
            }
        },
        confirmButton = {
            Button(
                onClick = { if (title.isNotBlank()) onSave(title, category, time) },
                colors = ButtonDefaults.buttonColors(containerColor = palette.fabBackground, contentColor = palette.fabForeground)
            ) {
                Text("Save")
            }
        },
        dismissButton = {
            TextButton(onClick = onDismiss) { Text("Cancel", color = palette.textSecondary) }
        }
    )
}
