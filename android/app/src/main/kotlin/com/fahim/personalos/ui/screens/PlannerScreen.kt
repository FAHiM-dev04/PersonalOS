package com.fahim.personalos.ui.screens

import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.DeleteOutline
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import com.fahim.personalos.domain.*
import com.fahim.personalos.ui.PersonalOsUiState
import com.fahim.personalos.ui.PersonalOsViewModel
import com.fahim.personalos.ui.components.*
import com.fahim.personalos.ui.theme.LocalPersonalOSPalette
import java.time.LocalDate

@Composable
fun PlannerScreen(
    state: PersonalOsUiState,
    vm: PersonalOsViewModel,
    initialTab: Int = 0
) {
    val palette = LocalPersonalOSPalette.current
    var selectedTab by remember(initialTab) { mutableIntStateOf(initialTab) }
    var showTaskDialog by remember { mutableStateOf(false) }
    var showNoteDialog by remember { mutableStateOf(false) }
    var editingNote by remember { mutableStateOf<NoteItem?>(null) }
    var noteSearch by remember { mutableStateOf("") }
    var newHabitTitle by remember { mutableStateOf("") }
    var newReminderTitle by remember { mutableStateOf("") }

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
                Text("Planner", style = MaterialTheme.typography.headlineLarge, color = palette.textPrimary)
                Text("Tasks, recurring schedules, notes, habits & reminders", style = MaterialTheme.typography.labelMedium, color = palette.textSecondary)
            }
            WhiteCircleFab(onClick = {
                when (selectedTab) {
                    1 -> { editingNote = null; showNoteDialog = true }
                    else -> showTaskDialog = true
                }
            })
        }

        CapsuleTabStrip(
            tabs = listOf("Tasks & Calendar", "Notes", "Habits", "Reminders"),
            selectedIndex = selectedTab,
            onSelect = { selectedTab = it }
        )
        Spacer(Modifier.height(12.dp))

        when (selectedTab) {
            0 -> LazyColumn(contentPadding = PaddingValues(bottom = 96.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                if (state.tasks.isEmpty()) {
                    item { BentoCard(Modifier.fillMaxWidth()) { Text("No tasks yet. Tap + to create one.", color = palette.textSecondary) } }
                }
                items(state.tasks, key = { it.id }) { task ->
                    BentoCard(modifier = Modifier.fillMaxWidth(), padding = 12.dp) {
                        Row(modifier = Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                            Checkbox(checked = task.isCompleted, onCheckedChange = { vm.toggleTask(task) })
                            Column(modifier = Modifier.weight(1f)) {
                                Text(task.title, style = MaterialTheme.typography.titleMedium, color = palette.textPrimary)
                                Text(
                                    "${task.scheduledDateIso} · ${task.startTimeText} · ${task.categoryTag} · ${task.recurrence}",
                                    style = MaterialTheme.typography.labelSmall,
                                    color = palette.textSecondary
                                )
                            }
                            IconButton(onClick = { vm.deleteTask(task.id) }) {
                                Icon(Icons.Outlined.DeleteOutline, contentDescription = "Delete", tint = palette.textSecondary)
                            }
                        }
                    }
                }
            }

            1 -> Column(modifier = Modifier.fillMaxSize()) {
                OutlinedTextField(
                    value = noteSearch,
                    onValueChange = { noteSearch = it },
                    placeholder = { Text("Search notes...") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth().padding(bottom = 10.dp)
                )
                val filtered = state.notes.filter {
                    noteSearch.isBlank() || it.title.contains(noteSearch, true) || it.content.contains(noteSearch, true)
                }
                LazyColumn(contentPadding = PaddingValues(bottom = 96.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    if (filtered.isEmpty()) {
                        item { BentoCard(Modifier.fillMaxWidth()) { Text("No notes saved yet. Tap + to write a note.", color = palette.textSecondary) } }
                    }
                    items(filtered, key = { it.id }) { note ->
                        BentoCard(
                            modifier = Modifier.fillMaxWidth(),
                            onClick = { editingNote = note; showNoteDialog = true }
                        ) {
                            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                                Text(note.title, style = MaterialTheme.typography.titleMedium, color = palette.textPrimary, modifier = Modifier.weight(1f))
                                IconButton(onClick = { vm.deleteNote(note.id) }) {
                                    Icon(Icons.Outlined.DeleteOutline, contentDescription = "Delete", tint = palette.textSecondary)
                                }
                            }
                            if (note.content.isNotBlank()) {
                                Text(note.content, style = MaterialTheme.typography.bodyMedium, color = palette.textSecondary, maxLines = 3)
                            }
                            if (note.tagsCsv.isNotBlank()) {
                                Spacer(Modifier.height(6.dp))
                                Text(note.tagsCsv, style = MaterialTheme.typography.labelSmall, color = palette.mintText)
                            }
                        }
                    }
                }
            }

            2 -> LazyColumn(contentPadding = PaddingValues(bottom = 96.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                item {
                    BentoCard(modifier = Modifier.fillMaxWidth()) {
                        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                            OutlinedTextField(
                                value = newHabitTitle,
                                onValueChange = { newHabitTitle = it },
                                label = { Text("New daily habit") },
                                singleLine = true,
                                modifier = Modifier.weight(1f)
                            )
                            Button(onClick = {
                                if (newHabitTitle.isNotBlank()) {
                                    vm.saveHabit(newHabitTitle)
                                    newHabitTitle = ""
                                }
                            }) { Text("Add") }
                        }
                    }
                }
                items(state.habits, key = { it.id }) { habit ->
                    val doneToday = state.habitRecords.any {
                        it.habitId == habit.id && it.dateIso == state.todayIso && it.isCompleted
                    }
                    BentoCard(modifier = Modifier.fillMaxWidth(), onClick = { vm.toggleHabitToday(habit.id) }) {
                        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Column {
                                Text(habit.title, style = MaterialTheme.typography.titleMedium, color = palette.textPrimary)
                                Text(if (doneToday) "Completed today" else "Tap to mark done today", style = MaterialTheme.typography.labelSmall, color = if (doneToday) palette.mintText else palette.textSecondary)
                            }
                            FilterPillChip(label = if (doneToday) "Done" else "Mark", selected = doneToday, onClick = { vm.toggleHabitToday(habit.id) })
                        }
                    }
                }
            }

            else -> LazyColumn(contentPadding = PaddingValues(bottom = 96.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                item {
                    BentoCard(modifier = Modifier.fillMaxWidth()) {
                        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                            OutlinedTextField(
                                value = newReminderTitle,
                                onValueChange = { newReminderTitle = it },
                                label = { Text("New reminder") },
                                singleLine = true,
                                modifier = Modifier.weight(1f)
                            )
                            Button(onClick = {
                                if (newReminderTitle.isNotBlank()) {
                                    vm.saveReminder(newReminderTitle, System.currentTimeMillis() + 3_600_000L)
                                    newReminderTitle = ""
                                }
                            }) { Text("Add") }
                        }
                    }
                }
                items(state.reminders, key = { it.id }) { r ->
                    BentoCard(modifier = Modifier.fillMaxWidth()) {
                        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Text(r.title, style = MaterialTheme.typography.titleMedium, color = palette.textPrimary, modifier = Modifier.weight(1f))
                            OutlinedButton(onClick = { vm.dismissReminder(r.id) }) { Text("Dismiss", color = palette.textPrimary) }
                        }
                    }
                }
            }
        }
    }

    if (showTaskDialog) {
        var title by remember { mutableStateOf("") }
        var category by remember { mutableStateOf("Personal") }
        var recurrence by remember { mutableStateOf(TaskRecurrence.None) }
        AlertDialog(
            onDismissRequest = { showTaskDialog = false },
            containerColor = palette.surfaceCard,
            title = { Text("New Planner Task", color = palette.textPrimary) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedTextField(value = title, onValueChange = { title = it }, label = { Text("Title") }, singleLine = true)
                    Row(modifier = Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        listOf("Academic", "Work", "Health", "Personal").forEach { c ->
                            FilterPillChip(label = c, selected = category == c, onClick = { category = c })
                        }
                    }
                    Row(modifier = Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        TaskRecurrence.entries.forEach { r ->
                            FilterPillChip(label = r.name, selected = recurrence == r, onClick = { recurrence = r })
                        }
                    }
                }
            },
            confirmButton = {
                Button(onClick = {
                    vm.saveTask(PlannerTask(title = title, categoryTag = category, scheduledDateIso = LocalDate.now().toString(), recurrence = recurrence))
                    showTaskDialog = false
                }) { Text("Save") }
            },
            dismissButton = { TextButton(onClick = { showTaskDialog = false }) { Text("Cancel") } }
        )
    }

    if (showNoteDialog) {
        var title by remember(editingNote) { mutableStateOf(editingNote?.title ?: "") }
        var content by remember(editingNote) { mutableStateOf(editingNote?.content ?: "") }
        var tags by remember(editingNote) { mutableStateOf(editingNote?.tagsCsv ?: "") }
        AlertDialog(
            onDismissRequest = { showNoteDialog = false },
            containerColor = palette.surfaceCard,
            title = { Text(if (editingNote == null) "New Note" else "Edit Note", color = palette.textPrimary) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedTextField(value = title, onValueChange = { title = it }, label = { Text("Title") }, singleLine = true)
                    OutlinedTextField(value = content, onValueChange = { content = it }, label = { Text("Content") }, minLines = 4)
                    OutlinedTextField(value = tags, onValueChange = { tags = it }, label = { Text("Tags (comma-separated)") }, singleLine = true)
                }
            },
            confirmButton = {
                Button(onClick = {
                    vm.saveNote(NoteItem(id = editingNote?.id ?: java.util.UUID.randomUUID().toString(), title = title, content = content, tagsCsv = tags))
                    showNoteDialog = false
                }) { Text("Save") }
            },
            dismissButton = { TextButton(onClick = { showNoteDialog = false }) { Text("Cancel") } }
        )
    }
}
