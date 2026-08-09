# 🧱 Mold Maker for SolidWorks

<img width="736" height="742" alt="Screenshot 2026-08-09 174511" src="https://github.com/user-attachments/assets/f609795b-026e-467c-afe2-1c6cc019a342" />

> Create a ready-to-use **two-part silicone mold** around any part in one click.

Built for makers, robotics, and product designers who need clean molds fast - without manual boolean chaos.

---

## ✨ Features

- 📦 **Automatic mold box** around the selected part (custom wall thickness)
- 🕳️ **Cavity generation** by subtracting the master model
- 🔓 **Flush alignment + micro open cut** (0.05 mm) so the mold actually opens on the chosen face
- 🔩 **4 alignment pin holes** with adjustable diameter & offset from cavity
- ✂️ **45° chamfers** on pin holes
- 📐 **Split plane + suppressed split** - unsuppress when you're ready to separate halves
- 🎨 **Color coding**
  - Metallic → mold body
  - Yellow → open cut
  - Red → pins
- 🖥️ Simple desktop UI (external `.exe`) - no macro menu hunting
- 📊 Progress bar during generation

---

## 🚀 How to use

1. Open **SolidWorks**
2. Open your **Part** (master model)
3. Run `MoldMaker.exe`
4. Set:
   - Wall thickness
   - Pin diameter
   - Offset from cavity
   - Pin direction
   - Model alignment (center / flush side)
   - Split direction
5. Click **✅ Create Mold**

Done. Adjust the suppressed split if needed, then save bodies / put halves into an assembly.

---

## ⚙️ Requirements

- SolidWorks (tested with recent versions)
- Windows
- .NET Framework 4.8

---

## 🛠️ Notes

- Keep SolidWorks open with a Part document active
- Split feature is created **suppressed** on purpose - so you can position the plane before cutting
- Designed for silicone overmold / soft-skin type parts (e.g. robotic finger covers)

---

## 📄 License

MIT

---

Made for practical monozukuri 🔧
