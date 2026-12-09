package com.fahim.personalos.domain

import java.math.BigDecimal
import java.math.RoundingMode
import java.util.UUID

enum class AssignmentType { Homework, LabReport, Project, Presentation, Quiz, MidtermPrep, FinalPrep, Research, Other }
enum class AssignmentStatus { NotStarted, InProgress, Completed, Submitted, Overdue }
enum class PriorityLevel { Low, Medium, High, Critical }
enum class ExaminationType { Quiz, Midterm, Final, Practical, Viva, Other }
enum class TransactionType { Income, Expense }
enum class PaymentMethod { Cash, BankTransfer, MobileBanking, DebitCard, CreditCard, Other }
enum class StudySessionMode { Manual, Pomodoro }
enum class StudySessionStatus { Active, Paused, Completed, Discarded }
enum class TaskRecurrence { None, Daily, Weekly, Monthly }
enum class AppThemeMode { Dark, Light, System }

data class Semester(
    val id: String = UUID.randomUUID().toString(),
    val name: String,
    val code: String = "",
    val startDateIso: String,
    val endDateIso: String,
    val isCurrent: Boolean = false,
    val isArchived: Boolean = false
)

data class Course(
    val id: String = UUID.randomUUID().toString(),
    val semesterId: String,
    val code: String,
    val name: String,
    val credit: Double = 3.0,
    val instructor: String = "",
    val description: String = "",
    val colorHex: String = "#E6927E",
    val isArchived: Boolean = false
)

data class Assignment(
    val id: String = UUID.randomUUID().toString(),
    val courseId: String?,
    val title: String,
    val description: String = "",
    val type: AssignmentType = AssignmentType.Homework,
    val dueAtUtcMillis: Long,
    val priority: PriorityLevel = PriorityLevel.Medium,
    val status: AssignmentStatus = AssignmentStatus.NotStarted,
    val completionPercent: Int = 0,
    val notes: String = "",
    val isArchived: Boolean = false
)

data class Examination(
    val id: String = UUID.randomUUID().toString(),
    val courseId: String,
    val title: String,
    val type: ExaminationType = ExaminationType.Midterm,
    val examAtUtcMillis: Long,
    val durationMinutes: Int = 90,
    val location: String = "",
    val isCompleted: Boolean = false
)

data class TransactionCategory(
    val id: String = UUID.randomUUID().toString(),
    val name: String,
    val type: TransactionType,
    val colorHex: String = "#97D8C8",
    val isSystemDefault: Boolean = false
)

/**
 * Monetary values are stored as exact integer minor units (paisa/cents, 100 = 1.00)
 * so financial arithmetic never uses floating-point types.
 */
data class FinancialTransaction(
    val id: String = UUID.randomUUID().toString(),
    val type: TransactionType,
    val amountMinor: Long,
    val currencyCode: String = "BDT",
    val categoryId: String,
    val categoryNameSnapshot: String,
    val transactionAtUtcMillis: Long,
    val paymentMethod: PaymentMethod = PaymentMethod.Cash,
    val description: String,
    val notes: String = "",
    val savingsGoalId: String? = null
)

data class Budget(
    val id: String = UUID.randomUUID().toString(),
    val categoryId: String,
    val year: Int,
    val month: Int,
    val limitMinor: Long,
    val alertThresholdPercent: Int = 80
)

data class SavingsGoal(
    val id: String = UUID.randomUUID().toString(),
    val title: String,
    val targetMinor: Long,
    val currentMinor: Long = 0L,
    val targetDateIso: String? = null,
    val colorHex: String = "#A8C7FA",
    val isCompleted: Boolean = false
)

data class StudySession(
    val id: String = UUID.randomUUID().toString(),
    val courseId: String?,
    val assignmentId: String?,
    val mode: StudySessionMode = StudySessionMode.Pomodoro,
    val status: StudySessionStatus = StudySessionStatus.Completed,
    val startAtUtcMillis: Long,
    val endAtUtcMillis: Long?,
    val activeSeconds: Int,
    val idleSeconds: Int = 0,
    val pausedSeconds: Int = 0,
    val pomodoroCycles: Int = 0,
    val notes: String = ""
) {
    val netStudySeconds: Int get() = activeSeconds.coerceAtLeast(0)
}

data class StudyGoal(
    val id: String = UUID.randomUUID().toString(),
    val title: String = "Daily & Weekly Focus Target",
    val dailyTargetMinutes: Int = 120,
    val weeklyTargetMinutes: Int = 840
)

data class PlannerTask(
    val id: String = UUID.randomUUID().toString(),
    val title: String,
    val description: String = "",
    val categoryTag: String = "Personal",
    val scheduledDateIso: String,
    val startTimeText: String = "09:00",
    val priority: PriorityLevel = PriorityLevel.Medium,
    val isCompleted: Boolean = false,
    val recurrence: TaskRecurrence = TaskRecurrence.None,
    val linkedAssignmentId: String? = null,
    val colorHex: String = "#E6927E"
)

data class NoteItem(
    val id: String = UUID.randomUUID().toString(),
    val title: String,
    val content: String,
    val courseId: String? = null,
    val isPinned: Boolean = false,
    val tagsCsv: String = "",
    val updatedAtUtcMillis: Long = System.currentTimeMillis()
)

data class Habit(
    val id: String = UUID.randomUUID().toString(),
    val title: String,
    val colorHex: String = "#97D8C8"
)

data class HabitRecord(
    val id: String = UUID.randomUUID().toString(),
    val habitId: String,
    val dateIso: String,
    val isCompleted: Boolean
)

data class ReminderItem(
    val id: String = UUID.randomUUID().toString(),
    val title: String,
    val remindAtUtcMillis: Long,
    val isDismissed: Boolean = false
)

data class AppSettings(
    val themeMode: AppThemeMode = AppThemeMode.Dark,
    val currencySymbol: String = "৳",
    val currencyCode: String = "BDT",
    val displayName: String = "Scholar",
    val pomodoroFocusMinutes: Int = 25,
    val pomodoroShortBreakMinutes: Int = 5,
    val pomodoroLongBreakMinutes: Int = 15,
    val notificationsEnabled: Boolean = true
)

fun formatMoney(minorUnits: Long, symbol: String): String {
    val decimal = BigDecimal.valueOf(minorUnits, 2).setScale(2, RoundingMode.HALF_UP)
    val stripped = if (decimal.remainder(BigDecimal.ONE).compareTo(BigDecimal.ZERO) == 0) {
        String.format("%,.0f", decimal)
    } else {
        String.format("%,.2f", decimal)
    }
    return "$symbol$stripped"
}

fun parseMajorToMinor(input: String): Long? {
    val cleaned = input.trim().replace(",", "")
    if (cleaned.isEmpty()) return null
    return try {
        val bd = BigDecimal(cleaned).movePointRight(2).setScale(0, RoundingMode.HALF_UP)
        bd.longValueExact()
    } catch (_: Exception) {
        null
    }
}
