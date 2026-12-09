package com.fahim.personalos.ui.screens

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.KeyboardArrowLeft
import androidx.compose.material.icons.automirrored.rounded.KeyboardArrowRight
import androidx.compose.material.icons.outlined.DeleteOutline
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.fahim.personalos.domain.*
import com.fahim.personalos.ui.PersonalOsUiState
import com.fahim.personalos.ui.PersonalOsViewModel
import com.fahim.personalos.ui.components.*
import com.fahim.personalos.ui.theme.LocalPersonalOSPalette
import java.time.Instant
import java.time.YearMonth
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.util.Locale

@Composable
fun FinanceScreen(
    state: PersonalOsUiState,
    vm: PersonalOsViewModel
) {
    val palette = LocalPersonalOSPalette.current
    val sym = state.settings.currencySymbol
    var selectedTab by remember { mutableIntStateOf(0) }
    var txTypeFilter by remember { mutableStateOf("All") }
    var searchQuery by remember { mutableStateOf("") }

    var showTxDialog by remember { mutableStateOf(false) }
    var showBudgetDialog by remember { mutableStateOf(false) }
    var showSavingsDialog by remember { mutableStateOf(false) }
    var showCategoryDialog by remember { mutableStateOf(false) }

    val catMap = remember(state.categories) { state.categories.associateBy { it.id } }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(horizontal = 14.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth().padding(bottom = 8.dp),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Column {
                Text("Finance", style = MaterialTheme.typography.headlineLarge, color = palette.textPrimary)
                Row(verticalAlignment = Alignment.CenterVertically) {
                    IconButton(onClick = { vm.shiftFinanceMonth(-1) }, modifier = Modifier.size(28.dp)) {
                        Icon(Icons.AutoMirrored.Rounded.KeyboardArrowLeft, contentDescription = "Previous", tint = palette.textSecondary)
                    }
                    Text(
                        text = state.selectedFinanceMonth.toString(),
                        style = MaterialTheme.typography.labelLarge,
                        color = palette.textSecondary
                    )
                    IconButton(onClick = { vm.shiftFinanceMonth(1) }, modifier = Modifier.size(28.dp)) {
                        Icon(Icons.AutoMirrored.Rounded.KeyboardArrowRight, contentDescription = "Next", tint = palette.textSecondary)
                    }
                }
            }
            WhiteCircleFab(onClick = {
                when (selectedTab) {
                    2 -> showBudgetDialog = true
                    3 -> showSavingsDialog = true
                    else -> showTxDialog = true
                }
            })
        }

        CapsuleTabStrip(
            tabs = listOf("Overview", "Transactions", "Budgets", "Savings & Categories"),
            selectedIndex = selectedTab,
            onSelect = { selectedTab = it }
        )
        Spacer(Modifier.height(12.dp))

        when (selectedTab) {
            0 -> LazyColumn(
                contentPadding = PaddingValues(bottom = 96.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                item {
                    PastelCard(background = palette.skyAccent, modifier = Modifier.fillMaxWidth()) {
                        Text("Lifetime Balance", style = MaterialTheme.typography.labelMedium, color = palette.skyInk.copy(alpha = 0.78f))
                        Text(formatMoney(state.lifetimeBalanceMinor, sym), style = MaterialTheme.typography.displayLarge, color = palette.skyInk)
                    }
                }
                item {
                    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        PastelCard(background = palette.mintAccent, modifier = Modifier.weight(1f)) {
                            Text("Month Income", style = MaterialTheme.typography.labelSmall, color = palette.mintInk.copy(alpha = 0.78f))
                            Text(formatMoney(state.monthIncomeMinor, sym), style = MaterialTheme.typography.titleLarge, color = palette.mintInk)
                        }
                        PastelCard(background = palette.coralAccent, modifier = Modifier.weight(1f)) {
                            Text("Month Expense", style = MaterialTheme.typography.labelSmall, color = palette.coralInk.copy(alpha = 0.78f))
                            Text(formatMoney(state.monthExpenseMinor, sym), style = MaterialTheme.typography.titleLarge, color = palette.coralInk)
                        }
                    }
                }
                // 6-Month Comparison Chart
                item {
                    val zone = ZoneId.systemDefault()
                    val months = (5 downTo 0).map { offset ->
                        val ym = state.selectedFinanceMonth.minusMonths(offset.toLong())
                        val txs = state.transactions.filter {
                            YearMonth.from(Instant.ofEpochMilli(it.transactionAtUtcMillis).atZone(zone)) == ym
                        }
                        Triple(
                            ym.month.name.take(3),
                            txs.filter { it.type == TransactionType.Income }.sumOf { it.amountMinor },
                            txs.filter { it.type == TransactionType.Expense }.sumOf { it.amountMinor }
                        )
                    }
                    val maxVal = months.maxOfOrNull { maxOf(it.second, it.third) }?.coerceAtLeast(1L) ?: 1L

                    BentoCard(modifier = Modifier.fillMaxWidth()) {
                        Text("6-Month Income vs Expense", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                        Spacer(Modifier.height(12.dp))
                        Row(
                            modifier = Modifier.fillMaxWidth().height(110.dp),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.Bottom
                        ) {
                            months.forEach { (label, inc, exp) ->
                                Column(horizontalAlignment = Alignment.CenterHorizontally, modifier = Modifier.weight(1f)) {
                                    Box(modifier = Modifier.height(82.dp), contentAlignment = Alignment.BottomCenter) {
                                        Canvas(modifier = Modifier.width(28.dp).fillMaxHeight()) {
                                            val incH = ((inc.toFloat() / maxVal) * size.height).coerceAtLeast(4f)
                                            val expH = ((exp.toFloat() / maxVal) * size.height).coerceAtLeast(4f)
                                            val barW = 10.dp.toPx()
                                            val r = 4.dp.toPx()
                                            drawRoundRect(
                                                color = palette.mintAccent,
                                                topLeft = Offset(2f, size.height - incH),
                                                size = Size(barW, incH),
                                                cornerRadius = CornerRadius(r, r)
                                            )
                                            drawRoundRect(
                                                color = palette.coralAccent,
                                                topLeft = Offset(barW + 6f, size.height - expH),
                                                size = Size(barW, expH),
                                                cornerRadius = CornerRadius(r, r)
                                            )
                                        }
                                    }
                                    Spacer(Modifier.height(4.dp))
                                    Text(label, style = MaterialTheme.typography.labelSmall, color = palette.textSecondary)
                                }
                            }
                        }
                    }
                }
                // Expense Breakdown
                item {
                    val monthExp = state.monthExpenseMinor.coerceAtLeast(1L)
                    val grouped = state.monthTransactions
                        .filter { it.type == TransactionType.Expense }
                        .groupBy { it.categoryId }
                        .map { (catId, list) ->
                            val sum = list.sumOf { it.amountMinor }
                            val cat = catMap[catId]
                            Triple(cat?.name ?: list.first().categoryNameSnapshot, cat?.colorHex ?: "#E6927E", sum)
                        }
                        .sortedByDescending { it.third }

                    BentoCard(modifier = Modifier.fillMaxWidth()) {
                        Text("Category Breakdown", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                        Spacer(Modifier.height(10.dp))
                        if (grouped.isEmpty()) {
                            Text("No expenses recorded this month.", color = palette.textSecondary)
                        } else {
                            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                                grouped.forEach { (name, colorHex, amt) ->
                                    val pct = (amt.toFloat() / monthExp).coerceIn(0f, 1f)
                                    Column {
                                        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                                            Text(name, style = MaterialTheme.typography.bodyMedium, color = palette.textPrimary)
                                            Text(formatMoney(amt, sym), style = MaterialTheme.typography.labelLarge, color = palette.coralText)
                                        }
                                        Spacer(Modifier.height(4.dp))
                                        LinearProgressIndicator(
                                            progress = { pct },
                                            modifier = Modifier.fillMaxWidth().height(6.dp).clip(RoundedCornerShape(4.dp)),
                                            color = parseColorOrFallback(colorHex, palette.coralAccent),
                                            trackColor = palette.surfacePill
                                        )
                                    }
                                }
                            }
                        }
                    }
                }
            }

            1 -> Column(modifier = Modifier.fillMaxSize()) {
                OutlinedTextField(
                    value = searchQuery,
                    onValueChange = { searchQuery = it },
                    placeholder = { Text("Search transactions...") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth().padding(bottom = 8.dp)
                )
                Row(
                    modifier = Modifier.horizontalScroll(rememberScrollState()).padding(bottom = 10.dp),
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    listOf("All", "Income", "Expense").forEach { m ->
                        FilterPillChip(label = m, selected = txTypeFilter == m, onClick = { txTypeFilter = m })
                    }
                }
                val filtered = state.transactions.filter { tx ->
                    (txTypeFilter == "All" || tx.type.name == txTypeFilter) &&
                        (searchQuery.isBlank() || tx.description.contains(searchQuery, true) || tx.categoryNameSnapshot.contains(searchQuery, true))
                }
                LazyColumn(contentPadding = PaddingValues(bottom = 96.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    if (filtered.isEmpty()) {
                        item { BentoCard(Modifier.fillMaxWidth()) { Text("No transactions found.", color = palette.textSecondary) } }
                    }
                    items(filtered, key = { it.id }) { tx ->
                        val catName = catMap[tx.categoryId]?.name ?: tx.categoryNameSnapshot
                        val dateText = Instant.ofEpochMilli(tx.transactionAtUtcMillis).atZone(ZoneId.systemDefault())
                            .format(DateTimeFormatter.ofPattern("MMM dd, h:mm a", Locale.US))
                        BentoCard(modifier = Modifier.fillMaxWidth(), padding = 14.dp) {
                            Row(modifier = Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                                Column(modifier = Modifier.weight(1f)) {
                                    Text(tx.description, style = MaterialTheme.typography.titleMedium, color = palette.textPrimary, maxLines = 1, overflow = TextOverflow.Ellipsis)
                                    Text("$catName · $dateText · ${tx.paymentMethod.name}", style = MaterialTheme.typography.labelSmall, color = palette.textSecondary)
                                }
                                Text(
                                    text = formatMoney(tx.amountMinor, sym),
                                    style = MaterialTheme.typography.titleMedium,
                                    color = if (tx.type == TransactionType.Income) palette.mintText else palette.coralText
                                )
                                IconButton(onClick = { vm.deleteTransaction(tx.id) }) {
                                    Icon(Icons.Outlined.DeleteOutline, contentDescription = "Delete", tint = palette.textSecondary)
                                }
                            }
                        }
                    }
                }
            }

            2 -> LazyColumn(contentPadding = PaddingValues(bottom = 96.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                if (state.budgets.isEmpty()) {
                    item { BentoCard(Modifier.fillMaxWidth()) { Text("No monthly budgets set. Tap + to create one.", color = palette.textSecondary) } }
                }
                items(state.budgets, key = { it.id }) { b ->
                    val spent = state.monthTransactions
                        .filter { it.type == TransactionType.Expense && it.categoryId == b.categoryId }
                        .sumOf { it.amountMinor }
                    val pct = DomainRules.calculateBudgetUsagePercent(spent, b.limitMinor)
                    val catName = catMap[b.categoryId]?.name ?: "Category"
                    BentoCard(modifier = Modifier.fillMaxWidth()) {
                        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Text(catName, style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                            Row(verticalAlignment = Alignment.CenterVertically) {
                                Text("${formatMoney(spent, sym)} / ${formatMoney(b.limitMinor, sym)}", style = MaterialTheme.typography.labelLarge, color = palette.coralText)
                                IconButton(onClick = { vm.deleteBudget(b.id) }) {
                                    Icon(Icons.Outlined.DeleteOutline, contentDescription = "Delete", tint = palette.textSecondary)
                                }
                            }
                        }
                        LinearProgressIndicator(
                            progress = { (pct / 100f).coerceIn(0f, 1f) },
                            modifier = Modifier.fillMaxWidth().height(7.dp).clip(RoundedCornerShape(4.dp)),
                            color = if (pct >= b.alertThresholdPercent) palette.coralAccent else palette.mintAccent,
                            trackColor = palette.surfacePill
                        )
                        Spacer(Modifier.height(4.dp))
                        Text("$pct% used", style = MaterialTheme.typography.labelSmall, color = palette.textSecondary)
                    }
                }
            }

            else -> LazyColumn(contentPadding = PaddingValues(bottom = 96.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                item {
                    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                        Text("Savings Goals", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                        TextButton(onClick = { showCategoryDialog = true }) { Text("+ Category", color = palette.skyText) }
                    }
                }
                items(state.savingsGoals, key = { it.id }) { g ->
                    val pct = if (g.targetMinor <= 0L) 0f else (g.currentMinor.toFloat() / g.targetMinor).coerceIn(0f, 1f)
                    BentoCard(modifier = Modifier.fillMaxWidth()) {
                        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Text(g.title, style = MaterialTheme.typography.titleMedium, color = palette.textPrimary)
                            OutlinedButton(onClick = { vm.contributeSavingsGoal(g.id, 100_000L) }) {
                                Text("+${sym}1,000", color = palette.mintText)
                            }
                        }
                        Spacer(Modifier.height(6.dp))
                        LinearProgressIndicator(
                            progress = { pct },
                            modifier = Modifier.fillMaxWidth().height(7.dp).clip(RoundedCornerShape(4.dp)),
                            color = palette.skyAccent,
                            trackColor = palette.surfacePill
                        )
                        Spacer(Modifier.height(4.dp))
                        Text("${formatMoney(g.currentMinor, sym)} / ${formatMoney(g.targetMinor, sym)}", style = MaterialTheme.typography.labelMedium, color = palette.textSecondary)
                    }
                }
                item { Text("Categories", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary) }
                items(state.categories, key = { it.id }) { c ->
                    BentoCard(modifier = Modifier.fillMaxWidth(), padding = 12.dp) {
                        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                            Text(c.name, style = MaterialTheme.typography.bodyLarge, color = palette.textPrimary)
                            Text(c.type.name, style = MaterialTheme.typography.labelMedium, color = palette.textSecondary)
                        }
                    }
                }
            }
        }
    }

    if (showTxDialog) {
        SimpleTransactionDialog(
            categories = state.categories,
            currencyCode = state.settings.currencyCode,
            onDismiss = { showTxDialog = false },
            onSave = { tx -> vm.saveTransaction(tx); showTxDialog = false }
        )
    }
    if (showBudgetDialog) {
        SimpleBudgetDialog(
            expenseCategories = state.categories.filter { it.type == TransactionType.Expense },
            ym = state.selectedFinanceMonth,
            onDismiss = { showBudgetDialog = false },
            onSave = { b -> vm.saveBudget(b); showBudgetDialog = false }
        )
    }
    if (showSavingsDialog) {
        SimpleSavingsGoalDialog(
            onDismiss = { showSavingsDialog = false },
            onSave = { g -> vm.saveSavingsGoal(g); showSavingsDialog = false }
        )
    }
    if (showCategoryDialog) {
        SimpleCategoryDialog(
            onDismiss = { showCategoryDialog = false },
            onSave = { c -> vm.saveCategory(c); showCategoryDialog = false }
        )
    }
}

@Composable
private fun SimpleTransactionDialog(
    categories: List<TransactionCategory>,
    currencyCode: String,
    onDismiss: () -> Unit,
    onSave: (FinancialTransaction) -> Unit
) {
    val palette = LocalPersonalOSPalette.current
    var type by remember { mutableStateOf(TransactionType.Expense) }
    val filteredCats = remember(type, categories) { categories.filter { it.type == type } }
    var catId by remember(type, categories) { mutableStateOf(filteredCats.firstOrNull()?.id ?: "") }
    var amountText by remember { mutableStateOf("") }
    var description by remember { mutableStateOf("") }
    var method by remember { mutableStateOf(PaymentMethod.Cash) }

    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = palette.surfaceCard,
        title = { Text("Record Transaction", color = palette.textPrimary) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    TransactionType.entries.forEach { t ->
                        FilterPillChip(label = t.name, selected = type == t, onClick = { type = t })
                    }
                }
                OutlinedTextField(value = amountText, onValueChange = { amountText = it }, label = { Text("Amount") }, singleLine = true)
                OutlinedTextField(value = description, onValueChange = { description = it }, label = { Text("Description") }, singleLine = true)
                Row(modifier = Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    filteredCats.forEach { c -> FilterPillChip(label = c.name, selected = catId == c.id, onClick = { catId = c.id }) }
                }
                Row(modifier = Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    PaymentMethod.entries.forEach { m -> FilterPillChip(label = m.name, selected = method == m, onClick = { method = m }) }
                }
            }
        },
        confirmButton = {
            Button(onClick = {
                val minor = parseMajorToMinor(amountText) ?: 0L
                val catName = filteredCats.firstOrNull { it.id == catId }?.name ?: "Other"
                onSave(
                    FinancialTransaction(
                        type = type,
                        amountMinor = minor,
                        currencyCode = currencyCode,
                        categoryId = catId,
                        categoryNameSnapshot = catName,
                        transactionAtUtcMillis = System.currentTimeMillis(),
                        paymentMethod = method,
                        description = description
                    )
                )
            }) { Text("Save") }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text("Cancel") } }
    )
}

@Composable
private fun SimpleBudgetDialog(expenseCategories: List<TransactionCategory>, ym: YearMonth, onDismiss: () -> Unit, onSave: (Budget) -> Unit) {
    val palette = LocalPersonalOSPalette.current
    var catId by remember { mutableStateOf(expenseCategories.firstOrNull()?.id ?: "") }
    var limitText by remember { mutableStateOf("5000") }
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = palette.surfaceCard,
        title = { Text("Monthly Budget ($ym)", color = palette.textPrimary) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Row(modifier = Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    expenseCategories.forEach { c -> FilterPillChip(label = c.name, selected = catId == c.id, onClick = { catId = c.id }) }
                }
                OutlinedTextField(value = limitText, onValueChange = { limitText = it }, label = { Text("Monthly Limit") }, singleLine = true)
            }
        },
        confirmButton = {
            Button(onClick = {
                val minor = parseMajorToMinor(limitText) ?: 0L
                onSave(Budget(categoryId = catId, year = ym.year, month = ym.monthValue, limitMinor = minor))
            }) { Text("Save") }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text("Cancel") } }
    )
}

@Composable
private fun SimpleSavingsGoalDialog(onDismiss: () -> Unit, onSave: (SavingsGoal) -> Unit) {
    val palette = LocalPersonalOSPalette.current
    var title by remember { mutableStateOf("") }
    var targetText by remember { mutableStateOf("50000") }
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = palette.surfaceCard,
        title = { Text("New Savings Goal", color = palette.textPrimary) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedTextField(value = title, onValueChange = { title = it }, label = { Text("Goal Title") }, singleLine = true)
                OutlinedTextField(value = targetText, onValueChange = { targetText = it }, label = { Text("Target Amount") }, singleLine = true)
            }
        },
        confirmButton = {
            Button(onClick = { onSave(SavingsGoal(title = title, targetMinor = parseMajorToMinor(targetText) ?: 0L)) }) { Text("Save") }
        },
        dismissButton = { TextButton(onClick = onDismiss) { Text("Cancel") } }
    )
}

@Composable
private fun SimpleCategoryDialog(onDismiss: () -> Unit, onSave: (TransactionCategory) -> Unit) {
    val palette = LocalPersonalOSPalette.current
    var name by remember { mutableStateOf("") }
    var type by remember { mutableStateOf(TransactionType.Expense) }
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = palette.surfaceCard,
        title = { Text("New Category", color = palette.textPrimary) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Category Name") }, singleLine = true)
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    TransactionType.entries.forEach { t -> FilterPillChip(label = t.name, selected = type == t, onClick = { type = t }) }
                }
            }
        },
        confirmButton = { Button(onClick = { onSave(TransactionCategory(name = name, type = type)) }) { Text("Save") } },
        dismissButton = { TextButton(onClick = onDismiss) { Text("Cancel") } }
    )
}
