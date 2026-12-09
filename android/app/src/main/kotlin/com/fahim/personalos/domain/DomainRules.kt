package com.fahim.personalos.domain

import java.math.BigDecimal
import java.math.RoundingMode
import java.time.LocalDate

class DomainValidationException(message: String) : IllegalArgumentException(message)

object DomainRules {
    /**
     * Completed or Submitted assignments are NEVER marked Overdue regardless of due timestamp.
     */
    fun evaluateAssignmentStatus(assignment: Assignment, nowUtcMillis: Long): AssignmentStatus {
        if (assignment.status == AssignmentStatus.Completed || assignment.status == AssignmentStatus.Submitted) {
            return assignment.status
        }
        return if (nowUtcMillis > assignment.dueAtUtcMillis) {
            AssignmentStatus.Overdue
        } else if (assignment.status == AssignmentStatus.Overdue) {
            AssignmentStatus.InProgress
        } else {
            assignment.status
        }
    }

    fun validatePositiveAmount(amountMinor: Long) {
        if (amountMinor <= 0L) {
            throw DomainValidationException("Amount must be greater than zero.")
        }
    }

    fun calculateLifetimeBalanceMinor(transactions: List<FinancialTransaction>): Long {
        var total = 0L
        for (tx in transactions) {
            total += if (tx.type == TransactionType.Income) tx.amountMinor else -tx.amountMinor
        }
        return total
    }

    fun calculateBudgetUsagePercent(spentMinor: Long, limitMinor: Long): Int {
        if (limitMinor <= 0L) return 0
        return BigDecimal.valueOf(spentMinor * 100L)
            .divide(BigDecimal.valueOf(limitMinor), 0, RoundingMode.HALF_UP)
            .toInt()
            .coerceAtLeast(0)
    }

    fun nextRecurringDate(currentDateIso: String, recurrence: TaskRecurrence): String? {
        if (recurrence == TaskRecurrence.None) return null
        val date = LocalDate.parse(currentDateIso)
        return when (recurrence) {
            TaskRecurrence.Daily -> date.plusDays(1).toString()
            TaskRecurrence.Weekly -> date.plusDays(7).toString()
            TaskRecurrence.Monthly -> date.plusMonths(1).toString()
            TaskRecurrence.None -> null
        }
    }

    fun calculateCourseProgressPercent(assignments: List<Assignment>): Int {
        val active = assignments.filter { !it.isArchived }
        if (active.isEmpty()) return 0
        val total = active.sumOf { a ->
            if (a.status == AssignmentStatus.Completed || a.status == AssignmentStatus.Submitted) 100
            else a.completionPercent.coerceIn(0, 100)
        }
        return (total.toDouble() / active.size).toInt()
    }
}
