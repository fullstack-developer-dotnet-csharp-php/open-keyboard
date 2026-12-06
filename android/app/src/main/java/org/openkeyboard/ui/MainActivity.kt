package org.openkeyboard.ui

import android.content.Intent
import android.net.Uri
import android.os.Bundle
import android.provider.OpenableColumns
import android.provider.Settings
import android.text.SpannableString
import android.text.Spanned
import android.text.method.LinkMovementMethod
import android.text.style.URLSpan
import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.view.inputmethod.EditorInfo
import android.view.inputmethod.InputMethodManager
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.RadioButton
import android.widget.TextView
import android.widget.Toast
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.widget.doAfterTextChanged
import androidx.recyclerview.widget.LinearLayoutManager
import androidx.recyclerview.widget.RecyclerView
import com.google.android.material.chip.Chip
import com.google.android.material.chip.ChipGroup
import com.google.android.material.dialog.MaterialAlertDialogBuilder
import com.google.android.material.materialswitch.MaterialSwitch
import org.openkeyboard.R
import org.openkeyboard.databinding.ActivityMainBinding
import org.openkeyboard.model.KeymapInfo
import org.openkeyboard.storage.KeymapRepository
import org.openkeyboard.suggestions.SuggestionManager

class MainActivity : AppCompatActivity() {

    private lateinit var binding: ActivityMainBinding
    private lateinit var repository: KeymapRepository
    private lateinit var suggestionManager: SuggestionManager
    private lateinit var adapter: KeymapAdapter
    private var allKeymaps = listOf<KeymapInfo>()

    private val xmlPickerLauncher = registerForActivityResult(ActivityResultContracts.GetContent()) { uri: Uri? ->
        if (uri != null) {
            val filename = getFileName(uri) ?: "custom_keymap.xml"
            val result = repository.importXmlFromUri(uri, filename)
            result.onSuccess { info ->
                Toast.makeText(this, getString(R.string.xml_import_success, info.displayName), Toast.LENGTH_LONG).show()
                refreshKeymapList()
                binding.chipFilterCustom.isChecked = true
            }.onFailure { err ->
                Toast.makeText(this, getString(R.string.xml_import_failed, err.localizedMessage), Toast.LENGTH_LONG).show()
            }
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        binding = ActivityMainBinding.inflate(layoutInflater)
        setContentView(binding.root)

        ViewCompat.setOnApplyWindowInsetsListener(binding.root) { v, insets ->
            val bars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            v.setPadding(bars.left, bars.top, bars.right, bars.bottom)
            insets
        }

        repository = KeymapRepository.getInstance(this)
        suggestionManager = SuggestionManager(this)

        setupButtons()
        setupPersonalizationAndFooter()
        setupFiltersAndSearch()
        setupRecyclerView()
        refreshKeymapList()
    }

    override fun onResume() {
        super.onResume()
        refreshPersonalizationStatus()
    }

    private fun setupPersonalizationAndFooter() {
        refreshPersonalizationStatus()

        binding.btnCustomizeEmojis.setOnClickListener {
            showEmojiCustomizerDialog()
        }

        binding.btnResetEmojis.setOnClickListener {
            repository.resetCustomEmojis()
            refreshPersonalizationStatus()
            Toast.makeText(this, "Emojis reset to default", Toast.LENGTH_SHORT).show()
        }

        binding.btnResetLearned.setOnClickListener {
            suggestionManager.clearLearnedWords()
            refreshPersonalizationStatus()
            Toast.makeText(this, "Learned word history cleared", Toast.LENGTH_SHORT).show()
        }

        val creditText = "Developed and maintained By Kavin Tech Services"
        val brandName = "Kavin Tech Services"
        val linkUrl = "https://www.linkedin.com/in/fullstack-developer-dotnet-csharp-php/"
        val spannable = SpannableString(creditText)
        val startIdx = creditText.indexOf(brandName)
        if (startIdx >= 0) {
            spannable.setSpan(URLSpan(linkUrl), startIdx, startIdx + brandName.length, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
        }
        binding.txtDeveloperCredit.text = spannable
        binding.txtDeveloperCredit.movementMethod = LinkMovementMethod.getInstance()
        binding.txtDeveloperCredit.setOnClickListener {
            startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(linkUrl)))
        }

        binding.txtPrivacyPolicy.setOnClickListener {
            startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("https://fullstack-developer-dotnet-csharp-php.github.io/open-keyboard/")))
        }
    }

    private fun refreshPersonalizationStatus() {
        val emojis = repository.getCustomEmojisList()
        val pages = ((emojis.size + 25) / 26).coerceAtLeast(1)
        val previewSlice = emojis.take(18).joinToString(" ") + if (emojis.size > 18) " … (+${emojis.size - 18} more)" else ""
        binding.txtEmojiPreview.text = "${emojis.size} emojis ($pages pages): $previewSlice"
        val (tamilLearned, engLearned) = suggestionManager.getLearnedCounts()
        binding.txtLearnedWordsStatus.text = "Auto-learning words: $tamilLearned Tamil, $engLearned English"
    }

    private fun showEmojiCustomizerDialog() {
        val density = resources.displayMetrics.density
        val pad = (16 * density).toInt()
        val container = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(pad, (8 * density).toInt(), pad, 0)
        }

        val currentKept = repository.getCustomEmojisList()
        val fullCatalog = (KeymapRepository.DEFAULT_EMOJIS + currentKept).distinct()
        val selectedSet = currentKept.toMutableSet()

        val countLabel = TextView(this).apply {
            textSize = 13f
            setTextColor(getColor(R.color.key_accent))
        }
        fun updateCountLabel() {
            val pages = ((selectedSet.size + 25) / 26).coerceAtLeast(1)
            countLabel.text = "Keeping ${selectedSet.size} emojis ($pages page${if (pages > 1) "s" else ""} of 26 keys). Tap any emoji to keep or remove:"
        }
        updateCountLabel()
        container.addView(countLabel)

        val chipGroup = ChipGroup(this)
        val chipList = mutableListOf<Pair<String, Chip>>()
        for (em in fullCatalog) {
            val chip = Chip(this).apply {
                text = em
                textSize = 18f
                isCheckable = true
                isChecked = selectedSet.contains(em)
                setOnCheckedChangeListener { _, isChecked ->
                    if (isChecked) selectedSet.add(em) else selectedSet.remove(em)
                    updateCountLabel()
                }
            }
            chipGroup.addView(chip)
            chipList.add(em to chip)
        }

        // Quick selection helper buttons: All / Top 26 / Clear
        val btnRow = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
        }
        val btnAll = com.google.android.material.button.MaterialButton(this, null, com.google.android.material.R.attr.materialButtonOutlinedStyle).apply {
            text = "All (${fullCatalog.size})"
            textSize = 11f
            setOnClickListener {
                chipList.forEach { (em, chip) ->
                    selectedSet.add(em)
                    chip.isChecked = true
                }
                updateCountLabel()
            }
        }
        val btnTop26 = com.google.android.material.button.MaterialButton(this, null, com.google.android.material.R.attr.materialButtonOutlinedStyle).apply {
            text = "Top 26"
            textSize = 11f
            setOnClickListener {
                val top = fullCatalog.take(26).toSet()
                selectedSet.clear()
                selectedSet.addAll(top)
                chipList.forEach { (em, chip) -> chip.isChecked = top.contains(em) }
                updateCountLabel()
            }
        }
        val btnClear = com.google.android.material.button.MaterialButton(this, null, com.google.android.material.R.attr.materialButtonOutlinedStyle).apply {
            text = "Clear"
            textSize = 11f
            setOnClickListener {
                selectedSet.clear()
                chipList.forEach { (_, chip) -> chip.isChecked = false }
                updateCountLabel()
            }
        }
        val btnLp = LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f).apply {
            marginEnd = (4 * density).toInt()
        }
        btnRow.addView(btnAll, btnLp)
        btnRow.addView(btnTop26, btnLp)
        btnRow.addView(btnClear, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f))
        val btnRowLp = LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT).apply {
            topMargin = (8 * density).toInt()
        }
        container.addView(btnRow, btnRowLp)

        val scroll = android.widget.ScrollView(this).apply {
            addView(chipGroup)
        }
        val scrollLp = LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, (210 * density).toInt()).apply {
            topMargin = (6 * density).toInt()
        }
        container.addView(scroll, scrollLp)

        val extraInput = EditText(this).apply {
            hint = "Optional: paste any extra emojis to add..."
            setHintTextColor(getColor(R.color.text_secondary))
            setTextColor(getColor(R.color.text_primary))
            textSize = 16f
            setBackgroundResource(R.drawable.edittext_bg)
            setPadding((10 * density).toInt(), (8 * density).toInt(), (10 * density).toInt(), (8 * density).toInt())
        }
        val inputLp = LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT).apply {
            topMargin = (8 * density).toInt()
        }
        container.addView(extraInput, inputLp)

        MaterialAlertDialogBuilder(this)
            .setTitle("Customize Keyboard Emojis")
            .setView(container)
            .setPositiveButton("Save") { _, _ ->
                val keptOrdered = fullCatalog.filter { selectedSet.contains(it) }
                val extras = repository.parseEmojiClusters(extraInput.text?.toString() ?: "")
                val saved = repository.saveCustomEmojisList(keptOrdered + extras)
                refreshPersonalizationStatus()
                Toast.makeText(this, "Saved ${saved.size} emojis", Toast.LENGTH_SHORT).show()
            }
            .setNeutralButton("Reset All") { _, _ ->
                repository.resetCustomEmojis()
                refreshPersonalizationStatus()
                Toast.makeText(this, "Restored all ${KeymapRepository.DEFAULT_EMOJIS.size} emojis", Toast.LENGTH_SHORT).show()
            }
            .setNegativeButton("Cancel", null)
            .show()
    }

    private fun setupButtons() {
        binding.btnEnableSettings.setOnClickListener {
            val intent = Intent(Settings.ACTION_INPUT_METHOD_SETTINGS)
            startActivity(intent)
        }

        binding.btnSelectIme.setOnClickListener {
            val imm = getSystemService(INPUT_METHOD_SERVICE) as InputMethodManager
            imm.showInputMethodPicker()
        }

        binding.btnUploadXml.setOnClickListener {
            xmlPickerLauncher.launch("*/*")
        }

        binding.editTestSearchField.setOnEditorActionListener { v, actionId, _ ->
            if (actionId == EditorInfo.IME_ACTION_SEARCH) {
                Toast.makeText(this, "🔍 Search executed: ${v.text}", Toast.LENGTH_SHORT).show()
                true
            } else false
        }
    }

    private fun setupFiltersAndSearch() {
        binding.editSearchKeymap.doAfterTextChanged {
            applyFilter()
        }

        binding.chipGroupFilter.setOnCheckedStateChangeListener { _, _ ->
            applyFilter()
        }
    }

    private fun setupRecyclerView() {
        adapter = KeymapAdapter(
            onSelected = { info ->
                repository.setActiveKeymapId(info.id)
                refreshKeymapList()
                Toast.makeText(this, "Active Keyboard: ${info.displayName}", Toast.LENGTH_SHORT).show()
            },
            onToggleEnabled = { info, enabled ->
                val success = repository.setKeymapEnabled(info.id, enabled)
                if (!success) {
                    Toast.makeText(this, "At least one layout must remain enabled on the keyboard", Toast.LENGTH_SHORT).show()
                }
                refreshKeymapList()
            },
            getActiveId = { repository.getActiveKeymapId() },
            isKeymapEnabled = { repository.isKeymapEnabled(it) }
        )
        binding.rvKeymaps.layoutManager = LinearLayoutManager(this)
        binding.rvKeymaps.adapter = adapter
    }

    private fun refreshKeymapList() {
        allKeymaps = repository.listAllKeymaps().sortedWith(Comparator { a, b ->
            when {
                a.id == "English" -> -1
                b.id == "English" -> 1
                a.id == "Tamil 26" -> -1
                b.id == "Tamil 26" -> 1
                else -> a.keyboard.compareTo(b.keyboard, ignoreCase = true)
            }
        })
        updateHeaderAndChips()
        applyFilter()
    }

    private fun updateHeaderAndChips() {
        val enabledIds = repository.getEnabledKeymapIds()
        val enabledCount = allKeymaps.count { enabledIds.contains(it.id) }
        val tamilCount = allKeymaps.count { it.language.equals("Tamil", ignoreCase = true) }
        val customCount = allKeymaps.count { !it.isBuiltIn }

        binding.txtEnabledCount.text = "Enabled on Keyboard: $enabledCount of ${allKeymaps.size}"
        binding.chipFilterEnabled.text = "Enabled ($enabledCount)"
        binding.chipFilterAll.text = "All XMLs (${allKeymaps.size})"
        binding.chipFilterTamil.text = "Tamil ($tamilCount)"
        binding.chipFilterCustom.text = "Custom ($customCount)"
    }

    private fun applyFilter() {
        val query = binding.editSearchKeymap.text?.toString()?.trim()?.lowercase() ?: ""
        val enabledIds = repository.getEnabledKeymapIds()

        val filteredByChip = when {
            binding.chipFilterEnabled.isChecked -> repository.getEnabledKeymaps()
            binding.chipFilterTamil.isChecked -> allKeymaps.filter { it.language.equals("Tamil", ignoreCase = true) }
            binding.chipFilterCustom.isChecked -> allKeymaps.filter { !it.isBuiltIn }
            else -> allKeymaps
        }

        val finalFiltered = if (query.isEmpty()) {
            filteredByChip
        } else {
            filteredByChip.filter {
                it.keyboard.lowercase().contains(query) ||
                it.language.lowercase().contains(query) ||
                it.author.lowercase().contains(query) ||
                it.filename.lowercase().contains(query)
            }
        }

        adapter.submitList(finalFiltered)
    }

    private fun getFileName(uri: Uri): String? {
        var name: String? = null
        val cursor = contentResolver.query(uri, null, null, null, null)
        cursor?.use {
            if (it.moveToFirst()) {
                val index = it.getColumnIndex(OpenableColumns.DISPLAY_NAME)
                if (index != -1) {
                    name = it.getString(index)
                }
            }
        }
        return name
    }

    class KeymapAdapter(
        private val onSelected: (KeymapInfo) -> Unit,
        private val onToggleEnabled: (KeymapInfo, Boolean) -> Unit,
        private val getActiveId: () -> String,
        private val isKeymapEnabled: (String) -> Boolean
    ) : RecyclerView.Adapter<KeymapAdapter.ViewHolder>() {

        private var items = listOf<KeymapInfo>()

        fun submitList(newItems: List<KeymapInfo>) {
            items = newItems
            notifyDataSetChanged()
        }

        override fun onCreateViewHolder(parent: ViewGroup, viewType: Int): ViewHolder {
            val view = LayoutInflater.from(parent.context).inflate(R.layout.item_keymap, parent, false)
            return ViewHolder(view)
        }

        override fun onBindViewHolder(holder: ViewHolder, position: Int) {
            val item = items[position]
            val isActive = item.id == getActiveId()
            val isEnabled = isKeymapEnabled(item.id)

            holder.radioSelected.isChecked = isActive
            holder.txtName.text = item.displayName
            holder.txtDetails.text = "${item.ruleCount} rules • Author: ${item.author}"
            holder.badgeSource.text = if (item.isBuiltIn) "BUILT-IN" else "CUSTOM"

            holder.badgeActive.visibility = if (isActive) View.VISIBLE else View.GONE

            // Avoid triggering listener during bind
            holder.switchEnabled.setOnCheckedChangeListener(null)
            holder.switchEnabled.isChecked = isEnabled
            holder.switchEnabled.setOnCheckedChangeListener { _, isChecked ->
                onToggleEnabled(item, isChecked)
            }

            holder.itemView.setOnClickListener {
                onSelected(item)
            }

            holder.radioSelected.setOnClickListener {
                onSelected(item)
            }
        }

        override fun getItemCount(): Int = items.size

        class ViewHolder(itemView: View) : RecyclerView.ViewHolder(itemView) {
            val radioSelected: RadioButton = itemView.findViewById(R.id.radioSelected)
            val txtName: TextView = itemView.findViewById(R.id.txtKeymapName)
            val badgeActive: TextView = itemView.findViewById(R.id.badgeActive)
            val txtDetails: TextView = itemView.findViewById(R.id.txtKeymapDetails)
            val badgeSource: TextView = itemView.findViewById(R.id.badgeSource)
            val switchEnabled: MaterialSwitch = itemView.findViewById(R.id.switchEnabled)
        }
    }
}
