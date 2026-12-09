package com.fahim.personalos.ui.screens

import androidx.compose.foundation.background
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fahim.personalos.domain.StudySession
import com.fahim.personalos.domain.StudySessionMode
import com.fahim.personalos.ui.PersonalOsUiState
import com.fahim.personalos.ui.PersonalOsViewModel
import com.fahim.personalos.ui.StudyTimerUiState
import com.fahim.personalos.ui.components.*
import com.fahim.personalos.ui.theme.LocalPersonalOSPalette
import java.time.Instant
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.util.Locale

@Composable
fun StudyObserverScreen(
    state: PersonalOsUiState,
    timer: StudyTimerUiState,
    vm: PersonalOsViewModel
) {
    val palette = LocalPersonalOSPalette.current
    var selectedTab by remember { mutableIntStateOf(0) }
    var selectedMode by remember { mutableStateOf(StudySessionMode.Pomodoro) }
    var selectedCourseId by remember { mutableStateOf<String?>(null) }
    var notes by remember { mutableStateOf("") }
    var reviewTarget by remember { mutableStateOf<StudySession?>(null) }
    var showGoalDialog by remember { mutableStateOf(false) }

    val courseMap = remember(state.courses) { state.courses.associateBy { it.id } }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(horizontal = 14.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth().padding(bottom = 10.dp),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Column {
                Text("Study Observer", style = MaterialTheme.typography.headlineLarge, color = palette.textPrimary)
                Text("Focus timer, Pomodoro & study analytics", style = MaterialTheme.typography.labelMedium, color = palette.textSecondary)
            }
            OutlinedButton(onClick = { showGoalDialog = true }) {
                Text("Goals", color = palette.textPrimary)
            }
        }

        CapsuleTabStrip(
            tabs = listOf("Focus Timer", "Sessions", "Analytics"),
            selectedIndex = selectedTab,
            onSelect = { selectedTab = it }
        )
        Spacer(Modifier.height(12.dp))

        when (selectedTab) {
            0 -> LazyColumn(contentPadding = PaddingValues(bottom = 96.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                item {
                    BentoCard(modifier = Modifier.fillMaxWidth(), padding = 24.dp) {
                        Column(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalAlignment = Alignment.CenterHorizontally
                        ) {
                            Box(
                                modifier = Modifier
                                    .clip(RoundedCornerShape(14.dp))
                                    .background(palette.surfacePill)
                                    .padding(horizontal = 14.dp, vertical = 5.dp)
                            ) {
                                Text(
                                    text = if (timer.isBreakPhase) "Break · ${timer.courseLabel}" else "${timer.mode} · ${timer.courseLabel}",
                                    style = MaterialTheme.typography.labelMedium,
                                    color = palette.mintText
                                )
                            }
                            Spacer(Modifier.height(16.dp))
                            Text(
                                text = timer.formattedClock,
                                fontSize = 56.sp,
                                style = MaterialTheme.typography.displayLarge,
                                color = palette.textPrimary
                            )
                            Text(
                                text = "Active ${timer.activeSeconds}s · Cycles ${timer.completedCycles}",
                                style = MaterialTheme.typography.labelMedium,
                                color = palette.textSecondary
                            )
                            Spacer(Modifier.height(20.dp))
                            if (!timer.isRunning) {
                                Button(
                                    onClick = {
                                        val course = selectedCourseId?.let { courseMap[it] }
                                        vm.startStudyTimer(selectedMode, course, null, notes)
                                    },
                                    colors = ButtonDefaults.buttonColors(containerColor = palette.fabBackground, contentColor = palette.fabForeground),
                                    shape = RoundedCornerShape(18.dp)
                                ) {
                                    Text("Start Focus", modifier = Modifier.padding(horizontal = 18.dp, vertical = 4.dp))
                                }
                            } else {
                                Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                                    OutlinedButton(onClick = { vm.togglePauseTimer() }, shape = RoundedCornerShape(18.dp)) {
                                        Text(if (timer.isPaused) "Resume" else "Pause", color = palette.textPrimary)
                                    }
                                    Button(
                                        onClick = { vm.stopAndSaveStudySession() },
                                        colors = ButtonDefaults.buttonColors(containerColor = palette.coralAccent, contentColor = palette.coralInk),
                                        shape = RoundedCornerShape(18.dp)
                                    ) {
                                        Text("Stop & Save")
                                    }
                                }
                            }
                        }
                    }
                }
                item {
                    BentoCard(modifier = Modifier.fillMaxWidth()) {
                        Text("Session Setup", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                        Spacer(Modifier.height(10.dp))
                        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                            StudySessionMode.entries.forEach { m ->
                                FilterPillChip(label = m.name, selected = selectedMode == m, onClick = { selectedMode = m })
                            }
                        }
                        Spacer(Modifier.height(10.dp))
                        Row(modifier = Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                            FilterPillChip(label = "General", selected = selectedCourseId == null, onClick = { selectedCourseId = null })
                            state.courses.forEach { c ->
                                FilterPillChip(label = c.code, selected = selectedCourseId == c.id, onClick = { selectedCourseId = c.id })
                            }
                        }
                        Spacer(Modifier.height(10.dp))
                        OutlinedTextField(
                            value = notes,
                            onValueChange = { notes = it },
                            label = { Text("Session Notes") },
                            singleLine = true,
                            modifier = Modifier.fillMaxWidth()
                        )
                    }
                }
            }

            1 -> LazyColumn(contentPadding = PaddingValues(bottom = 96.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                if (state.studySessions.isEmpty()) {
                    item { BentoCard(Modifier.fillMaxWidth()) { Text("No study sessions recorded yet.", color = palette.textSecondary) } }
                }
                items(state.studySessions, key = { it.id }) { s ->
                    val course = s.courseId?.let { courseMap[it] }
                    val timeText = Instant.ofEpochMilli(s.startAtUtcMillis).atZone(ZoneId.systemDefault())
                        .format(DateTimeFormatter.ofPattern("MMM dd, h:mm a", Locale.US))
                    BentoCard(modifier = Modifier.fillMaxWidth(), padding = 14.dp) {
                        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Column(modifier = Modifier.weight(1f)) {
                                Text(course?.let { "${it.code} · ${it.name}" } ?: "General Study", style = MaterialTheme.typography.titleMedium, color = palette.textPrimary)
                                Text("$timeText · ${s.mode} · ${s.netStudySeconds / 60}m active", style = MaterialTheme.typography.labelMedium, color = palette.textSecondary)
                            }
                            OutlinedButton(onClick = { reviewTarget = s }) {
                                Text("Edit", color = palette.textPrimary)
                            }
                        }
                    }
                }
            }

            else -> LazyColumn(contentPadding = PaddingValues(bottom = 96.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                item {
                    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        PastelCard(background = palette.mintAccent, modifier = Modifier.weight(1f)) {
                            Text("Today", style = MaterialTheme.typography.labelSmall, color = palette.mintInk.copy(alpha = 0.78f))
                            Text("${state.todayStudyMinutes} min", style = MaterialTheme.typography.headlineMedium, color = palette.mintInk)
                            Text("Goal ${state.studyGoal.dailyTargetMinutes}m", style = MaterialTheme.typography.labelSmall, color = palette.mintInk.copy(alpha = 0.75f))
                        }
                        PastelCard(background = palette.skyAccent, modifier = Modifier.weight(1f)) {
                            Text("This Week", style = MaterialTheme.typography.labelSmall, color = palette.skyInk.copy(alpha = 0.78f))
                            Text("${state.weeklyStudyMinutes} min", style = MaterialTheme.typography.headlineMedium, color = palette.skyInk)
                            Text("Streak ${state.studyStreakDays}d", style = MaterialTheme.typography.labelSmall, color = palette.skyInk.copy(alpha = 0.75f))
                        }
                    }
                }
                item {
                    BentoCard(modifier = Modifier.fillMaxWidth()) {
                        Text("7-Day Study Goal Progress", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                        Spacer(Modifier.height(12.dp))
                        HatchedHabitBarsChart(bars = state.weeklyStudyBars)
                    }
                }
            }
        }
    }

    reviewTarget?.let { session ->
        var minsText by remember { mutableStateOf((session.netStudySeconds / 60).toString()) }
        var noteText by remember { mutableStateOf(session.notes) }
        AlertDialog(
            onDismissRequest = { reviewTarget = null },
            containerColor = palette.surfaceCard,
            title = { Text("Adjust Study Session", color = palette.textPrimary) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedTextField(value = minsText, onValueChange = { minsText = it }, label = { Text("Active Minutes") }, singleLine = true)
                    OutlinedTextField(value = noteText, onValueChange = { noteText = it }, label = { Text("Notes") })
                }
            },
            confirmButton = {
                Button(onClick = {
                    vm.adjustStudySession(session, minsText.toIntOrNull() ?: 0, noteText)
                    reviewTarget = null
                }) { Text("Save") }
            },
            dismissButton = {
                TextButton(onClick = { vm.discardStudySession(session.id); reviewTarget = null }) {
                    Text("Discard", color = palette.dangerText)
                }
            }
        )
    }

    if (showGoalDialog) {
        var dailyText by remember { mutableStateOf(state.studyGoal.dailyTargetMinutes.toString()) }
        var weeklyText by remember { mutableStateOf(state.studyGoal.weeklyTargetMinutes.toString()) }
        AlertDialog(
            onDismissRequest = { showGoalDialog = false },
            containerColor = palette.surfaceCard,
            title = { Text("Study Goals", color = palette.textPrimary) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedTextField(value = dailyText, onValueChange = { dailyText = it }, label = { Text("Daily Target (min)") }, singleLine = true)
                    OutlinedTextField(value = weeklyText, onValueChange = { weeklyText = it }, label = { Text("Weekly Target (min)") }, singleLine = true)
                }
            },
            confirmButton = {
                Button(onClick = {
                    vm.saveStudyGoal(dailyText.toIntOrNull() ?: 120, weeklyText.toIntOrNull() ?: 840)
                    showGoalDialog = false
                }) { Text("Save") }
            },
            dismissButton = { TextButton(onClick = { showGoalDialog = false }) { Text("Cancel") } }
        )
    }
}
