# UmaParser

Advanced performance analysis for uma trainers.  The main goal is to give better visibility into
detailed performance data for Team Trials, to help identify where  to best target your efforts
in improving your team.

Some of the features are also useful for CMs, Room matches, and Practice rooms.

## Update: 3.0.0
A web-based version of the app is now available [here](https://stratowagon.github.io/UmaParser/).
This should have all the same features as the windows app, but can run in your browser.  You still
just drag and drop files into the window.  Options settings are stored in local browser storage.

## Prereqs
You will need to have a tool to collect json API captures of races to use this.
A non-invasive tool for this is Werseter's excellent [UmaDump](https://werseter.github.io/umadump/).
You could also use something more technical like [HorseACT](https://github.com/ayaliz/horseACT).
Any tool that can capture the standard TT race structure as json should work.

If you have the global Steam client installed, this app will try to read up-to-date
names and skill data from the master mdb at the default location or a custom location.
Otherwise it will use the embedded fallback master data, which may not be up-to-date.

## Usage
Drag and drop one or more .json files containing TT results onto the app.  If you drop files
multiple times, it will add them to the current loaded data (ignoring duplicates).  You can
reset the data using File -> Clear All Data.

### Team Trials
For full analysis, drop multiple Team Trials files that all contain the same team members.
Any files with different teams will disable some of the analysis, but the Results tab will help
identify which files are different.

The header of each column in the Results tab will show the full filename for that column.

### Champions Meet, Room Match, and Practice Room
These files can also be dropped in (but not mixed with Team Trials).  They will show skill and
track data for all local player umas found in the files.  Duplicate veterans are differentiated
by their rating score.


### Results Tab
If you drop multiple Team Trials captures and they all contain the exact same roster, the
Results tab will show individual and total scores in a fixed roster-order grid for easy
copying into any spreadsheet.

If there are any differences in the rosters (different umas, changed running style, different team
assignment) then the Results tab will show the filenames in the header and character names in the
rows, with any outliers highlighted.  This allows you to still use the Results tab to identify
which files are different.  Uma moves within the same team (including ace swaps) are OK.

In both cases, the columns are sorted by file timestamps, and the full filenames are visible as
tooltips on the headers.

### Team Analysis Tab
This tab is for comparing the performance of all 15 umas in your Team Trials squad across
the sample set.  All scores on this tab are not including bonuses to make the comparisons
more consistent.

This tab is only enabled for Team Trials files when they all have the same roster.

All scores on this tab are normalized by removing support, opponent, and ace bonuses to make
comparisons consistent.  Each column header has a tooltip to explain what it is showing.

The "Ace Delta" column is comparing the umas within one team to their ace to see if you might
be better off swapping aces.  However this requires a decently large sample size to be meaningful,
so take the recommendations with a grain of salt.


### Performance Tab
Visualization ~~stolen from~~inspired by [Chernobyl Liquidator's work](https://tachyon.satki.org/).
Stacked base-score bars for the Team Trials umas in the loaded set. All files must be Team
Trials, but this tab does not require the same roster across every file the way Team Analysis
does.  The current lineup (based on the newest file in the batch) will be highlighted.

Each row shows a stacked bar breaking down the different buckets (normalized without bonuses)
for that uma averaged across all races. Under each bar, a thin line shows the P25–P75 range,
a median tick, min/max dots, and a P90 marker. Hover a row for details on the bucket averages.

A row is one trained uma, one running style, and one distance. The same uma in two styles,
or in two distances, will show as different rows. Each row's race count and stats use only
the trials that match that style and distance.

A short sample is marked if the race count is low. With the defaults, fewer than 10 races is red,
10 through 19 are yellow, and 20 or more has no mark. Both cutoffs are editable under
Options → Performance.


### Skills Tab
This tab provides detailed information for an uma's skill activations across multiple races.
This can be used to identify skills that are not proccing frequently enough, which can be useful
for both Team Trials and Champions Meet.

Any uma in the dropped files can be selected from the dropdown, including non-TT files.

### Tracks Tab
This tab provides detailed breakdowns of the uma's performance on individual tracks.  For TT,
this requires a decent sample size to be useful because of the random track selection.
