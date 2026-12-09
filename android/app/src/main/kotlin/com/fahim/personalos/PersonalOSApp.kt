package com.fahim.personalos

import android.app.Application
import com.fahim.personalos.data.PersonalOsRepository

class PersonalOSApp : Application() {
    lateinit var repository: PersonalOsRepository
        private set

    override fun onCreate() {
        super.onCreate()
        repository = PersonalOsRepository(this)
    }
}
