package com.fahim.personalos

import com.fahim.personalos.domain.*
import org.junit.Assert.*
import org.junit.Test

class DomainRulesTest {
    @Test
    fun completedAndSubmittedAssignmentsAreNeverMarkedOverdue() {
        val pastDue = 1_000_000L
        val now = 2_000_000L

        val inProgress = Assignment(courseId = null, title = "HW1", dueAtUtcMillis = pastDue, status = AssignmentStatus.InProgress)
        val completed = Assignment(courseId = null, title = "HW2", dueAtUtcMillis = pastDue, status = AssignmentStatus.Completed)
        val submitted = Assignment(courseId = null, title = "HW3", dueAtUtcMillis = pastDue, status = AssignmentStatus.Submitted)

        assertEquals(AssignmentStatus.Overdue, DomainRules.evaluateAssignmentStatus(inProgress, now))
        assertEquals(AssignmentStatus.Completed, DomainRules.evaluateAssignmentStatus(completed, now))
        assertEquals(AssignmentStatus.Submitted, DomainRules.evaluateAssignmentStatus(submitted, now))
    }

    @Test
    fun lifetimeBalanceCalculatesExactMinorUnitsAcrossAllHistory() {
        val txs = listOf(
            FinancialTransaction(type = TransactionType.Income, amountMinor = 2500050L, categoryId = "1", categoryNameSnapshot = "Salary", transactionAtUtcMillis = 1L, description = "Dec"),
            FinancialTransaction(type = TransactionType.Expense, amountMinor = 432075L, categoryId = "2", categoryNameSnapshot = "Food", transactionAtUtcMillis = 2L, description = "Lunch")
        )
        val balance = DomainRules.calculateLifetimeBalanceMinor(txs)
        assertEquals(2067975L, balance)
        assertEquals("৳20,679.75", formatMoney(balance, "৳"))
    }

    @Test
    fun studySessionExcludesIdleAndPausedTime() {
        val session = StudySession(
            courseId = null,
            assignmentId = null,
            startAtUtcMillis = 1000L,
            endAtUtcMillis = 5000L,
            activeSeconds = 1800,
            idleSeconds = 600,
            pausedSeconds = 300
        )
        assertEquals(1800, session.netStudySeconds)
    }

    @Test
    fun nextRecurringDateAdvancesCleanly() {
        assertEquals("2026-12-10", DomainRules.nextRecurringDate("2026-12-09", TaskRecurrence.Daily))
        assertEquals("2026-12-16", DomainRules.nextRecurringDate("2026-12-09", TaskRecurrence.Weekly))
        assertEquals("2027-01-09", DomainRules.nextRecurringDate("2026-12-09", TaskRecurrence.Monthly))
        assertNull(DomainRules.nextRecurringDate("2026-12-09", TaskRecurrence.None))
    }
}
