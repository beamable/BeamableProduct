package com.beamable.push

import android.app.job.JobInfo
import android.app.job.JobParameters
import android.app.job.JobScheduler
import android.app.job.JobService
import android.content.ComponentName
import android.content.Context
import android.util.Log

/**
 * Replays persisted funnel events once the device has network again. A push that lands while the
 * phone is in Doze has no network, so its funnel POST fails and is persisted; without this job it
 * would only be replayed when the player reopens the app (configureAuth). JobScheduler instead of
 * a connectivity callback because the app process is usually gone by the time the network returns.
 */
class FunnelReplayJob : JobService() {

    override fun onStartJob(params: JobParameters): Boolean {
        BeamableAnalytics.flushPendingFunnel(this, persistOnFailure = true) { transportFailed ->
            jobFinished(params, transportFailed)
        }
        return true
    }

    // The flush runs to completion on the analytics executor; failures are re-persisted there.
    override fun onStopJob(params: JobParameters): Boolean = true

    companion object {
        private const val TAG = "BeamableAnalytics"

        // Job ids are shared with the host app's own jobs, so use one an app won't pick by hand.
        private val JOB_ID = "com.beamable.push.FunnelReplayJob".hashCode()

        fun schedule(context: Context) {
            val job = JobInfo.Builder(JOB_ID, ComponentName(context, FunnelReplayJob::class.java))
                .setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY)
                .build()
            try {
                context.getSystemService(JobScheduler::class.java).schedule(job)
            } catch (t: Throwable) {
                Log.w(TAG, "funnel replay job not scheduled: ${t.message}")
            }
        }
    }
}
