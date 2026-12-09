package com.fahim.personalos

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.*
import androidx.compose.material3.*
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LifecycleEventEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import com.fahim.personalos.ui.PersonalOsViewModel
import com.fahim.personalos.ui.components.DotGridBackground
import com.fahim.personalos.ui.components.PersonalOsTopBar
import com.fahim.personalos.ui.screens.*
import com.fahim.personalos.ui.theme.LocalPersonalOSPalette
import com.fahim.personalos.ui.theme.PersonalOSTheme

private data class NavTabItem(val label: String, val icon: ImageVector)

@OptIn(ExperimentalMaterial3Api::class)
class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            val vm: PersonalOsViewModel = viewModel()
            val state by vm.uiState.collectAsStateWithLifecycle()
            val timer by vm.timerState.collectAsStateWithLifecycle()
            val syncStatus by vm.syncStatus.collectAsStateWithLifecycle()

            LifecycleEventEffect(Lifecycle.Event.ON_RESUME) {
                vm.syncNow()
            }

            var selectedTab by remember { mutableIntStateOf(0) }
            var plannerInitialTab by remember { mutableIntStateOf(0) }
            var academicInitialTab by remember { mutableIntStateOf(2) }
            var showReports by remember { mutableStateOf(false) }
            var showSettings by remember { mutableStateOf(false) }

            val snackbarHostState = remember { SnackbarHostState() }
            LaunchedEffect(state.statusMessage, state.errorMessage) {
                val msg = state.errorMessage ?: state.statusMessage
                if (!msg.isNullOrBlank()) {
                    snackbarHostState.showSnackbar(msg)
                    vm.clearMessages()
                }
            }

            PersonalOSTheme(themeMode = state.settings.themeMode) {
                val palette = LocalPersonalOSPalette.current
                val navItems = listOf(
                    NavTabItem("Home", Icons.Outlined.Home),
                    NavTabItem("Academic", Icons.Outlined.School),
                    NavTabItem("Finance", Icons.Outlined.AccountBalanceWallet),
                    NavTabItem("Study", Icons.Outlined.Timer),
                    NavTabItem("Planner", Icons.Outlined.EventNote)
                )

                DotGridBackground {
                    Scaffold(
                        containerColor = androidx.compose.ui.graphics.Color.Transparent,
                        snackbarHost = { SnackbarHost(snackbarHostState) },
                        topBar = {
                            Box(modifier = Modifier.statusBarsPadding()) {
                                PersonalOsTopBar(
                                    timerStatusText = timer.topBarText,
                                    isTimerRunning = timer.isRunning,
                                    onTimerClick = {
                                        showReports = false
                                        showSettings = false
                                        selectedTab = 3
                                    },
                                    onThemeToggle = { vm.toggleQuickTheme() },
                                    onReportsClick = {
                                        showSettings = false
                                        showReports = !showReports
                                    },
                                    onSettingsClick = {
                                        showReports = false
                                        showSettings = !showSettings
                                    }
                                )
                            }
                        },
                        bottomBar = {
                            if (!showReports && !showSettings) {
                                Surface(
                                    color = palette.surfaceCard,
                                    shape = RoundedCornerShape(topStart = 22.dp, topEnd = 22.dp),
                                    border = BorderStroke(1.dp, palette.borderSubtle),
                                    modifier = Modifier.fillMaxWidth()
                                ) {
                                    NavigationBar(
                                        containerColor = androidx.compose.ui.graphics.Color.Transparent,
                                        tonalElevation = 0.dp,
                                        modifier = Modifier.navigationBarsPadding()
                                    ) {
                                        navItems.forEachIndexed { index, item ->
                                            NavigationBarItem(
                                                selected = selectedTab == index,
                                                onClick = { selectedTab = index },
                                                icon = { Icon(item.icon, contentDescription = item.label) },
                                                label = { Text(item.label, style = MaterialTheme.typography.labelSmall) },
                                                colors = NavigationBarItemDefaults.colors(
                                                    selectedIconColor = palette.coralInk,
                                                    selectedTextColor = palette.textPrimary,
                                                    indicatorColor = palette.coralAccent,
                                                    unselectedIconColor = palette.textSecondary,
                                                    unselectedTextColor = palette.textSecondary
                                                )
                                            )
                                        }
                                    }
                                }
                            }
                        }
                    ) { innerPadding ->
                        PullToRefreshBox(
                            isRefreshing = state.isRefreshing || syncStatus.isSyncing,
                            onRefresh = { vm.pullToRefresh() },
                            modifier = Modifier.fillMaxSize().padding(innerPadding)
                        ) {
                            when {
                                showReports -> ReportsScreen(vm = vm, onBack = { showReports = false })
                                showSettings -> SettingsScreen(state = state, syncStatus = syncStatus, vm = vm, onBack = { showSettings = false })
                                selectedTab == 0 -> DashboardScreen(
                                    state = state,
                                    vm = vm,
                                    onNavigateTab = { selectedTab = it },
                                    onOpenNotes = { plannerInitialTab = 1; selectedTab = 4 },
                                    onOpenAssignments = { academicInitialTab = 2; selectedTab = 1 }
                                )
                                selectedTab == 1 -> AcademicScreen(state = state, vm = vm, initialTab = academicInitialTab)
                                selectedTab == 2 -> FinanceScreen(state = state, vm = vm)
                                selectedTab == 3 -> StudyObserverScreen(state = state, timer = timer, vm = vm)
                                else -> PlannerScreen(state = state, vm = vm, initialTab = plannerInitialTab)
                            }
                        }
                    }
                }
            }
        }
    }
}
