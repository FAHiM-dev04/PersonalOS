package com.fahim.personalos

import android.app.Application
import com.fahim.personalos.data.CloudSyncManager
import com.fahim.personalos.data.PersonalOsRepository

class PersonalOSApp : Application() {
    lateinit var repository: PersonalOsRepository
        private set
    lateinit var syncManager: CloudSyncManager
        private set

    override fun onCreate() {
        super.onCreate()
        repository = PersonalOsRepository(this)
        syncManager = CloudSyncManager(
            dbProvider = { repository.getWritableDatabase() },
            onRemoteApplied = { repository.notifyRemoteDataApplied() }
        )
        repository.onLocalChange = { syncManager.notifyLocalDataChanged() }
        syncManager.initialize()
    }
}
