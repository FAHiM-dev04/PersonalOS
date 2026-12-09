package com.fahim.personalos.ui.screens

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Archive
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.DeleteOutline
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.unit.dp
import com.fahim.personalos.domain.*
import com.fahim.personalos.ui.PersonalOsUiState
import com.fahim.personalos.ui.PersonalOsViewModel
import com.fahim.personalos.ui.components.*
import com.fahim.personalos.ui.theme.LocalPersonalOSPalette
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.util.Locale

@Composable
fun AcademicScreen(
    state: PersonalOsUiState,
    vm: PersonalOsViewModel,
    initialTab: Int = 2
) {
    val palette = LocalPersonalOSPalette.current
    var selectedTab by remember(initialTab) { mutableIntStateOf(initialTab) }
    var assignmentFilter by remember { mutableStateOf("Upcoming") }

    var showSemesterDialog by remember { mutableStateOf(false) }
    var showCourseDialog by remember { mutableStateOf(false) }
    var showAssignmentDialog by remember { mutableStateOf(false) }
    var showExamDialog by remember { mutableStateOf(false) }

    val now = System.currentTimeMillis()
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
                Text("Academic", style = MaterialTheme.typography.headlineLarge, color = palette.textPrimary)
                Text("Semesters, courses, deadlines & exams", style = MaterialTheme.typography.labelMedium, color = palette.textSecondary)
            }
            WhiteCircleFab(onClick = {
                when (selectedTab) {
                    0 -> showSemesterDialog = true
                    1 -> showCourseDialog = true
                    2 -> showAssignmentDialog = true
                    else -> showExamDialog = true
                }
            })
        }

        CapsuleTabStrip(
            tabs = listOf("Semesters", "Courses", "Assignments", "Exams"),
            selectedIndex = selectedTab,
            onSelect = { selectedTab = it }
        )
        Spacer(Modifier.height(12.dp))

        when (selectedTab) {
            0 -> LazyColumn(
                contentPadding = PaddingValues(bottom = 96.dp),
                verticalArrangement = Arrangement.spacedBy(10.dp)
            ) {
                if (state.semesters.isEmpty()) {
                    item { BentoCard(Modifier.fillMaxWidth()) { Text("No semesters yet. Tap + to create your active semester.", color = palette.textSecondary) } }
                }
                items(state.semesters, key = { it.id }) { sem ->
                    BentoCard(modifier = Modifier.fillMaxWidth()) {
                        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Column(modifier = Modifier.weight(1f)) {
                                if (sem.isCurrent) {
                                    Box(
                                        modifier = Modifier
                                            .clip(RoundedCornerShape(8.dp))
                                            .background(palette.mintAccent)
                                            .padding(horizontal = 8.dp, vertical = 2.dp)
                                    ) {
                                        Text("CURRENT", style = MaterialTheme.typography.labelSmall, color = palette.mintInk)
                                    }
                                    Spacer(Modifier.height(4.dp))
                                }
                                Text(sem.name, style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                                Text("${sem.startDateIso} → ${sem.endDateIso}", style = MaterialTheme.typography.labelMedium, color = palette.textSecondary)
                            }
                            IconButton(onClick = { vm.deleteSemester(sem.id) }) {
                                Icon(Icons.Outlined.DeleteOutline, contentDescription = "Delete", tint = palette.textSecondary)
                            }
                        }
                    }
                }
            }

            1 -> Column(modifier = Modifier.fillMaxSize()) {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    FilterPillChip(
                        label = if (state.showArchivedCourses) "Showing Archived" else "Show Archived",
                        selected = state.showArchivedCourses,
                        onClick = { vm.toggleShowArchivedCourses() }
                    )
                }
                Spacer(Modifier.height(10.dp))
                LazyColumn(
                    contentPadding = PaddingValues(bottom = 96.dp),
                    verticalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    if (state.courses.isEmpty()) {
                        item { BentoCard(Modifier.fillMaxWidth()) { Text("No visible courses. Tap + to add one or toggle 'Show Archived'.", color = palette.textSecondary) } }
                    }
                    items(state.courses, key = { it.id }) { course ->
                        val courseAssignments = state.assignments.filter { it.courseId == course.id }
                        val progress = DomainRules.calculateCourseProgressPercent(courseAssignments)
                        val studyMins = state.studySessions.filter { it.courseId == course.id }.sumOf { it.netStudySeconds } / 60

                        BentoCard(modifier = Modifier.fillMaxWidth()) {
                            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                                Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
                                    Box(
                                        modifier = Modifier
                                            .clip(RoundedCornerShape(8.dp))
                                            .background(parseColorOrFallback(course.colorHex, palette.coralAccent))
                                            .padding(horizontal = 10.dp, vertical = 4.dp)
                                    ) {
                                        Text(course.code, style = MaterialTheme.typography.labelMedium, color = palette.coralInk)
                                    }
                                    if (course.isArchived) {
                                        Box(
                                            modifier = Modifier
                                                .clip(RoundedCornerShape(8.dp))
                                                .background(palette.surfacePill)
                                                .padding(horizontal = 8.dp, vertical = 4.dp)
                                        ) {
                                            Text("ARCHIVED", style = MaterialTheme.typography.labelSmall, color = palette.textSecondary)
                                        }
                                    }
                                }
                                Row(verticalAlignment = Alignment.CenterVertically) {
                                    IconButton(onClick = { vm.archiveCourse(course.id, !course.isArchived) }) {
                                        Icon(Icons.Outlined.Archive, contentDescription = if (course.isArchived) "Restore" else "Archive", tint = palette.textSecondary)
                                    }
                                    IconButton(onClick = { vm.deleteCourse(course.id) }) {
                                        Icon(Icons.Outlined.DeleteOutline, contentDescription = "Delete", tint = palette.textSecondary)
                                    }
                                }
                            }
                        Spacer(Modifier.height(6.dp))
                        Text(course.name, style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                        if (course.instructor.isNotBlank()) {
                            Text(course.instructor, style = MaterialTheme.typography.labelMedium, color = palette.textSecondary)
                        }
                        Spacer(Modifier.height(10.dp))
                        LinearProgressIndicator(
                            progress = { progress / 100f },
                            modifier = Modifier.fillMaxWidth().height(6.dp).clip(RoundedCornerShape(4.dp)),
                            color = palette.mintAccent,
                            trackColor = palette.surfacePill
                        )
                        Spacer(Modifier.height(6.dp))
                        Text(
                            "$progress% done · ${studyMins}m studied · ${course.credit} cr",
                            style = MaterialTheme.typography.labelMedium,
                            color = palette.mintText
                        )
                    }
                }
            }
            }

            2 -> Column(modifier = Modifier.fillMaxSize()) {
                Row(
                    modifier = Modifier.horizontalScroll(rememberScrollState()).padding(bottom = 10.dp),
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    listOf("Upcoming", "Overdue", "Completed", "All").forEach { mode ->
                        FilterPillChip(label = mode, selected = assignmentFilter == mode, onClick = { assignmentFilter = mode })
                    }
                }
                val filtered = state.assignments.filter { a ->
                    val eff = DomainRules.evaluateAssignmentStatus(a, now)
                    when (assignmentFilter) {
                        "Upcoming" -> eff == AssignmentStatus.NotStarted || eff == AssignmentStatus.InProgress
                        "Overdue" -> eff == AssignmentStatus.Overdue
                        "Completed" -> eff == AssignmentStatus.Completed || eff == AssignmentStatus.Submitted
                        else -> true
                    }
                }
                LazyColumn(
                    contentPadding = PaddingValues(bottom = 96.dp),
                    verticalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    if (filtered.isEmpty()) {
                        item { BentoCard(Modifier.fillMaxWidth()) { Text("No assignments match '$assignmentFilter'.", color = palette.textSecondary) } }
                    }
                    items(filtered, key = { it.id }) { a ->
                        val eff = DomainRules.evaluateAssignmentStatus(a, now)
                        val course = a.courseId?.let { courseMap[it] }
                        val dueText = Instant.ofEpochMilli(a.dueAtUtcMillis).atZone(ZoneId.systemDefault())
                            .format(DateTimeFormatter.ofPattern("MMM dd, h:mm a", Locale.US))
                        BentoCard(modifier = Modifier.fillMaxWidth()) {
                            Row(modifier = Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                                Column(modifier = Modifier.weight(1f)) {
                                    Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
                                        Box(
                                            modifier = Modifier
                                                .clip(RoundedCornerShape(6.dp))
                                                .background(parseColorOrFallback(course?.colorHex ?: "#A8C7FA"))
                                                .padding(horizontal = 8.dp, vertical = 2.dp)
                                        ) {
                                            Text(course?.code ?: "GEN", style = MaterialTheme.typography.labelSmall, color = palette.coralInk)
                                        }
                                        Text(eff.name, style = MaterialTheme.typography.labelSmall, color = palette.coralText)
                                        Text("· ${a.priority.name}", style = MaterialTheme.typography.labelSmall, color = palette.skyText)
                                    }
                                    Spacer(Modifier.height(4.dp))
                                    Text(a.title, style = MaterialTheme.typography.titleMedium, color = palette.textPrimary)
                                    Text("Due $dueText", style = MaterialTheme.typography.labelMedium, color = palette.textSecondary)
                                }
                                if (eff != AssignmentStatus.Submitted) {
                                    IconButton(onClick = { vm.submitAssignment(a.id) }) {
                                        Icon(Icons.Outlined.CheckCircle, contentDescription = "Submit", tint = palette.mintText)
                                    }
                                }
                                IconButton(onClick = { vm.archiveAssignment(a.id) }) {
                                    Icon(Icons.Outlined.Archive, contentDescription = "Archive", tint = palette.textSecondary)
                                }
                            }
                        }
                    }
                }
            }

            else -> LazyColumn(
                contentPadding = PaddingValues(bottom = 96.dp),
                verticalArrangement = Arrangement.spacedBy(10.dp)
            ) {
                if (state.examinations.isEmpty()) {
                    item { BentoCard(Modifier.fillMaxWidth()) { Text("No examinations scheduled yet.", color = palette.textSecondary) } }
                }
                items(state.examinations, key = { it.id }) { exam ->
                    val course = courseMap[exam.courseId]
                    val dateText = Instant.ofEpochMilli(exam.examAtUtcMillis).atZone(ZoneId.systemDefault())
                        .format(DateTimeFormatter.ofPattern("MMM dd, yyyy · h:mm a", Locale.US))
                    BentoCard(modifier = Modifier.fillMaxWidth()) {
                        Row(modifier = Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                            Column(modifier = Modifier.weight(1f)) {
                                Text("${course?.code ?: "COURSE"} · ${exam.type.name}", style = MaterialTheme.typography.labelSmall, color = palette.skyText)
                                Text(exam.title, style = MaterialTheme.typography.titleMedium, color = palette.textPrimary)
                                Text("$dateText · ${exam.durationMinutes}m · ${exam.location}", style = MaterialTheme.typography.labelMedium, color = palette.textSecondary)
                            }
                            IconButton(onClick = { vm.deleteExamination(exam.id) }) {
                                Icon(Icons.Outlined.DeleteOutline, contentDescription = "Delete", tint = palette.textSecondary)
                            }
                        }
                    }
                }
            }
        }
    }

    if (showSemesterDialog) {
        SimpleSemesterDialog(
            onDismiss = { showSemesterDialog = false },
            onSave = { name, code ->
                vm.saveSemester(
                    Semester(
                        name = name,
                        code = code,
                        startDateIso = LocalDate.now().toString(),
                        endDateIso = LocalDate.now().plusMonths(4).toString(),
                        isCurrent = true
                    )
                )
                showSemesterDialog = false
            }
        )
    }

    if (showCourseDialog) {
        SimpleCourseDialog(
            semesters = state.semesters,
            onDismiss = { showCourseDialog = false },
            onSave = { semId, code, name, instructor, color ->
                vm.saveCourse(Course(semesterId = semId, code = code, name = name, instructor = instructor, colorHex = color))
                showCourseDialog = false
            }
        )
    }

    if (showAssignmentDialog) {
        SimpleAssignmentDialog(
            courses = state.courses,
            onDismiss = { showAssignmentDialog = false },
            onSave = { courseId, title, daysUntilDue, priority ->
                val due = System.currentTimeMillis() + daysUntilDue.coerceAtLeast(1) * 86_400_000L
                vm.saveAssignment(Assignment(courseId = courseId, title = title, dueAtUtcMillis = due, priority = priority))
                showAssignmentDialog = false
            }
        )
    }

    if (showExamDialog) {
        SimpleExamDialog(
            courses = state.courses,
            onDismiss = { showExamDialog = false },
            onSave = { courseId, title, daysFromNow, room ->
                val at = System.currentTimeMillis() + daysFromNow.coerceAtLeast(1) * 86_400_000L
                vm.saveExamination(Examination(courseId = courseId, title = title, examAtUtcMillis = at, location = room))
                showExamDialog = false
            }
        )
    }
}

@Composable
private fun SimpleSemesterDialog(onDismiss: () -> Unit, onSave: (String, String) -> Unit) {
    val palette = LocalPersonalOSPalette.current
    var name by remember { mutableStateOf("") }
    var code by remember { mutableStateOf("") }
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = palette.surfaceCard,
        title = { Text("New Semester", color = palette.textPrimary) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Semester Name (e.g. Fall 2026)") }, singleLine = true)
                OutlinedTextField(value = code, onValueChange = { code = it }, label = { Text("Code (e.g. F26)") }, singleLine = true)
            }
        },
        confirmButton = { Button(onClick = { onSave(name, code) }) { Text("Save") } },
        dismissButton = { TextButton(onClick = onDismiss) { Text("Cancel") } }
    )
}

@Composable
private fun SimpleCourseDialog(semesters: List<Semester>, onDismiss: () -> Unit, onSave: (String, String, String, String, String) -> Unit) {
    val palette = LocalPersonalOSPalette.current
    var selectedSemId by remember { mutableStateOf(semesters.firstOrNull()?.id ?: "") }
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var instructor by remember { mutableStateOf("") }
    var color by remember { mutableStateOf("#E6927E") }
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = palette.surfaceCard,
        title = { Text("New Course", color = palette.textPrimary) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                if (semesters.isEmpty()) {
                    Text("Create a semester first.", color = palette.dangerText)
                } else {
                    Row(modifier = Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        semesters.forEach { s -> FilterPillChip(label = s.name, selected = selectedSemId == s.id, onClick = { selectedSemId = s.id }) }
                    }
                    OutlinedTextField(value = code, onValueChange = { code = it }, label = { Text("Course Code (e.g. CSE310)") }, singleLine = true)
                    OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Course Name") }, singleLine = true)
                    OutlinedTextField(value = instructor, onValueChange = { instructor = it }, label = { Text("Instructor") }, singleLine = true)
                    Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        listOf("#E6927E", "#97D8C8", "#A8C7FA", "#F59E0B").forEach { hex ->
                            Box(
                                modifier = Modifier
                                    .size(28.dp)
                                    .clip(RoundedCornerShape(8.dp))
                                    .background(parseColorOrFallback(hex))
                                    .clickable { color = hex }
                            )
                        }
                    }
                }
            }
        },
        confirmButton = {
            Button(enabled = semesters.isNotEmpty(), onClick = { onSave(selectedSemId, code, name, instructor, color) }) { Text("Save") }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text("Cancel") } }
    )
}

@Composable
private fun SimpleAssignmentDialog(courses: List<Course>, onDismiss: () -> Unit, onSave: (String?, String, Long, PriorityLevel) -> Unit) {
    val palette = LocalPersonalOSPalette.current
    var courseId by remember { mutableStateOf(courses.firstOrNull()?.id) }
    var title by remember { mutableStateOf("") }
    var days by remember { mutableStateOf("3") }
    var priority by remember { mutableStateOf(PriorityLevel.Medium) }
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = palette.surfaceCard,
        title = { Text("New Assignment", color = palette.textPrimary) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                if (courses.isNotEmpty()) {
                    Row(modifier = Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        courses.forEach { c -> FilterPillChip(label = c.code, selected = courseId == c.id, onClick = { courseId = c.id }) }
                    }
                }
                OutlinedTextField(value = title, onValueChange = { title = it }, label = { Text("Assignment Title") }, singleLine = true)
                OutlinedTextField(value = days, onValueChange = { days = it }, label = { Text("Due in (days)") }, singleLine = true)
                Row(modifier = Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    PriorityLevel.entries.forEach { p -> FilterPillChip(label = p.name, selected = priority == p, onClick = { priority = p }) }
                }
            }
        },
        confirmButton = { Button(onClick = { onSave(courseId, title, days.toLongOrNull() ?: 3L, priority) }) { Text("Save") } },
        dismissButton = { TextButton(onClick = onDismiss) { Text("Cancel") } }
    )
}

@Composable
private fun SimpleExamDialog(courses: List<Course>, onDismiss: () -> Unit, onSave: (String, String, Long, String) -> Unit) {
    val palette = LocalPersonalOSPalette.current
    var courseId by remember { mutableStateOf(courses.firstOrNull()?.id ?: "") }
    var title by remember { mutableStateOf("") }
    var days by remember { mutableStateOf("14") }
    var room by remember { mutableStateOf("Room 302") }
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = palette.surfaceCard,
        title = { Text("Schedule Examination", color = palette.textPrimary) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                if (courses.isEmpty()) {
                    Text("Add a course first.", color = palette.dangerText)
                } else {
                    Row(modifier = Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        courses.forEach { c -> FilterPillChip(label = c.code, selected = courseId == c.id, onClick = { courseId = c.id }) }
                    }
                    OutlinedTextField(value = title, onValueChange = { title = it }, label = { Text("Exam Title (e.g. Midterm 1)") }, singleLine = true)
                    OutlinedTextField(value = days, onValueChange = { days = it }, label = { Text("Days from today") }, singleLine = true)
                    OutlinedTextField(value = room, onValueChange = { room = it }, label = { Text("Location / Room") }, singleLine = true)
                }
            }
        },
        confirmButton = { Button(enabled = courses.isNotEmpty(), onClick = { onSave(courseId, title, days.toLongOrNull() ?: 14L, room) }) { Text("Save") } },
        dismissButton = { TextButton(onClick = onDismiss) { Text("Cancel") } }
    )
}
