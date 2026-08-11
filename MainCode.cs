using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace MoldMaker_by_LEX
{
    public partial class Form1 : Form
    {
        private int featureCountBefore = 0;

        public Form1()
        {
            InitializeComponent();
            InitForm();
        }

        private void InitForm()
        {
            this.Text = "🧱 Mold Maker v0.9.5";
            btnCreate.Text = "✅ Create";
            btnCancel.Text = "❌ Close";
            if (btnUndo != null) btnUndo.Text = "↩ Undo Mold"; // not work

            cmbPinDir.Items.Clear();
            cmbPinDir.Items.Add("1 - X (Left-Right)");
            cmbPinDir.Items.Add("2 - Y (Front-Back)");
            cmbPinDir.Items.Add("3 - Z (Top-Bottom)");
            cmbPinDir.SelectedIndex = 2;

            cmbAlign.Items.Clear();
            cmbAlign.Items.Add("0 - Center");
            cmbAlign.Items.Add("1 - Flush Bottom + open");
            cmbAlign.Items.Add("2 - Flush Top + open");
            cmbAlign.Items.Add("3 - Flush Left + open");
            cmbAlign.Items.Add("4 - Flush Right + open");
            cmbAlign.Items.Add("5 - Flush Front + open");
            cmbAlign.Items.Add("6 - Flush Back + open");
            cmbAlign.SelectedIndex = 0;

            cmbSplitDir.Items.Clear();
            cmbSplitDir.Items.Add("1 - along X");
            cmbSplitDir.Items.Add("2 - along Y");
            cmbSplitDir.Items.Add("3 - along Z");
            cmbSplitDir.SelectedIndex = 2;

            cmbPinCount.Items.Clear();
            cmbPinCount.Items.Add("4 pins");
            cmbPinCount.Items.Add("6 pins");
            cmbPinCount.Items.Add("9 pins");   // was 8, now 9
            cmbPinCount.SelectedIndex = 0;

            cmbHoleType.Items.Clear();
            cmbHoleType.Items.Add("Custom diameter");
            cmbHoleType.Items.Add("M2 (SHCS)");
            cmbHoleType.Items.Add("M3 (SHCS)");
            cmbHoleType.Items.Add("M4 (SHCS)");
            cmbHoleType.Items.Add("M5 (SHCS)");
            cmbHoleType.Items.Add("M6 (SHCS)");
            cmbHoleType.SelectedIndex = 0;
            cmbHoleType.SelectedIndexChanged += CmbHoleType_SelectedIndexChanged;

            txtWall.Text = "6";
            txtPinDia.Text = "3";
            txtPinOff.Text = "3";

            if (progressBar1 != null)
            {
                progressBar1.Minimum = 0;
                progressBar1.Maximum = 100;
                progressBar1.Value = 0;
                progressBar1.Visible = false;
            }

            UpdatePinDiaEnabled();
        }

        private void CmbHoleType_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdatePinDiaEnabled();
        }

        private void UpdatePinDiaEnabled()
        {
            bool isCustom = (cmbHoleType.SelectedIndex <= 0);
            txtPinDia.Enabled = isCustom;

            if (!isCustom)
            {
                switch (cmbHoleType.SelectedIndex)
                {
                    case 1: txtPinDia.Text = "2.4"; break;
                    case 2: txtPinDia.Text = "3.7"; break;
                    case 3: txtPinDia.Text = "4.8"; break;
                    case 4: txtPinDia.Text = "5.8"; break;
                    case 5: txtPinDia.Text = "6.8"; break;
                }
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        // ===================== UNDO (FeatureManager walk) =====================
        private void btnUndo_Click(object sender, EventArgs e)
        {
            try
            {
                SldWorks swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
                ModelDoc2 swModel = (ModelDoc2)swApp.ActiveDoc;
                if (swModel == null)
                {
                    MessageBox.Show("SolidWorks document not found");
                    return;
                }

                string[] targetNames = {
                    "Split_Halves_SUPPRESSED",
                    "Split_Plane",
                    "Pin_Chamfers",
                    "Screw_Holes_Full",
                    "Pin_Holes",
                    "Open_0.05mm",
                    "Cavity",
                    "Mold_Box"
                };

                int deleted = 0;

                // Walk the feature tree from the end
                for (int pass = 0; pass < 5; pass++)
                {
                    Feature feat = (Feature)swModel.FirstFeature();
                    while (feat != null)
                    {
                        string name = feat.Name;
                        bool shouldDelete = false;

                        foreach (string t in targetNames)
                        {
                            if (name.Equals(t, StringComparison.OrdinalIgnoreCase))
                            {
                                shouldDelete = true;
                                break;
                            }
                        }

                        // Also catch temporary bodies if any left
                        if (name.StartsWith("PinBody_") || name.StartsWith("CboreBody_") ||
                            name.StartsWith("UnderBody_") || name.StartsWith("NutBody_"))
                        {
                            shouldDelete = true;
                        }

                        Feature next = (Feature)feat.GetNextFeature();

                        if (shouldDelete)
                        {
                            feat.Select2(false, 0);
                            swModel.EditDelete();
                            deleted++;
                        }

                        feat = next;
                    }
                }

                swModel.ClearSelection2(true);
                swModel.ForceRebuild3(true);

                MessageBox.Show("Undo finished.\nDeleted objects: " + deleted);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Undo error: " + ex.Message);
            }
        }

        private void btnCreate_Click(object sender, EventArgs e)
        {
            if (progressBar1 != null)
            {
                progressBar1.Visible = true;
                progressBar1.Value = 0;
                Application.DoEvents();
            }

            double wall = 0, pinDia = 0, pinOff = 0;
            if (!double.TryParse(txtWall.Text, out wall) || wall <= 0)
            {
                MessageBox.Show("Wall thickness must be greater than 0");
                if (progressBar1 != null) progressBar1.Visible = false;
                return;
            }

            double.TryParse(txtPinDia.Text, out pinDia);
            double.TryParse(txtPinOff.Text, out pinOff);
            if (pinDia <= 0) pinDia = 3.0;
            if (pinOff <= 0) pinOff = 3.0;

            int pinDir = cmbPinDir.SelectedIndex + 1;
            int align = cmbAlign.SelectedIndex;
            int splitDir = cmbSplitDir.SelectedIndex + 1;
            int holeType = cmbHoleType.SelectedIndex;

            // 0 → 4, 1 → 6, 2 → 9
            int pinCount = 4;
            if (cmbPinCount.SelectedIndex == 1) pinCount = 6;
            if (cmbPinCount.SelectedIndex == 2) pinCount = 9;

            try
            {
                CreateMold(wall / 1000.0, pinDia / 1000.0, pinOff / 1000.0, pinDir, align, splitDir, holeType, pinCount);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }

            if (progressBar1 != null)
            {
                progressBar1.Value = 100;
                Application.DoEvents();
                progressBar1.Visible = false;
            }
        }

        private void UpdateProgress(int value)
        {
            if (progressBar1 == null) return;
            if (value < 0) value = 0;
            if (value > 100) value = 100;
            progressBar1.Value = value;
            Application.DoEvents();
        }

        private DispatchWrapper[] ObjectArrayToDispatchWrapperArray(object[] objects)
        {
            if (objects == null) return null;
            DispatchWrapper[] d = new DispatchWrapper[objects.Length];
            for (int i = 0; i < objects.Length; i++)
                d[i] = new DispatchWrapper(objects[i]);
            return d;
        }

        private void CreateMold(double wall, double pinDia, double pinOff, int pinDir, int align, int splitDir, int holeType, int pinCount)
        {
            SldWorks swApp = null;
            try { swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application"); }
            catch { MessageBox.Show("SolidWorks is not running"); return; }

            ModelDoc2 swModel = (ModelDoc2)swApp.ActiveDoc;
            if (swModel == null || swModel.GetType() != (int)swDocumentTypes_e.swDocPART)
            {
                MessageBox.Show("Open a Part first");
                return;
            }

            PartDoc swPart = (PartDoc)swModel;
            FeatureManager swFeatMgr = swModel.FeatureManager;
            ModelDocExtension swExt = swModel.Extension;
            Modeler swModeler = swApp.IGetModeler();
            SelectionMgr swSelMgr = (SelectionMgr)swModel.SelectionManager;

            bool boolstatus = false;
            swModel.ForceRebuild3(true);
            featureCountBefore = swModel.GetFeatureCount();

            double holeRadius;
            double cbRadius = 0, cbDepth = 0;
            double underRadius = 0, underDepth = 0;
            double nutRadius = 0, nutDepth = 0;
            bool isScrewMode = (holeType >= 1 && holeType <= 5);

            if (isScrewMode)
            {
                switch (holeType)
                {
                    case 1:
                        holeRadius = 2.40 / 2000.0;
                        cbRadius = 4.50 / 2000.0; cbDepth = 2.80 / 1000.0;
                        underRadius = 3.40 / 2000.0; underDepth = 0.60 / 1000.0;
                        nutRadius = 4.80 / 2000.0; nutDepth = 2.40 / 1000.0;
                        break;
                    case 2:
                        holeRadius = 3.70 / 2000.0;
                        cbRadius = 6.60 / 2000.0; cbDepth = 3.80 / 1000.0;
                        underRadius = 4.80 / 2000.0; underDepth = 0.70 / 1000.0;
                        nutRadius = 6.40 / 2000.0; nutDepth = 3.00 / 1000.0;
                        break;
                    case 3:
                        holeRadius = 4.80 / 2000.0;
                        cbRadius = 8.40 / 2000.0; cbDepth = 5.00 / 1000.0;
                        underRadius = 6.20 / 2000.0; underDepth = 0.80 / 1000.0;
                        nutRadius = 8.00 / 2000.0; nutDepth = 3.60 / 1000.0;
                        break;
                    case 4:
                        holeRadius = 5.80 / 2000.0;
                        cbRadius = 10.00 / 2000.0; cbDepth = 6.20 / 1000.0;
                        underRadius = 7.40 / 2000.0; underDepth = 0.90 / 1000.0;
                        nutRadius = 9.40 / 2000.0; nutDepth = 4.40 / 1000.0;
                        break;
                    case 5:
                        holeRadius = 6.80 / 2000.0;
                        cbRadius = 11.50 / 2000.0; cbDepth = 7.50 / 1000.0;
                        underRadius = 8.60 / 2000.0; underDepth = 1.00 / 1000.0;
                        nutRadius = 11.20 / 2000.0; nutDepth = 5.40 / 1000.0;
                        break;
                    default:
                        holeRadius = pinDia / 2.0;
                        break;
                }
            }
            else holeRadius = pinDia / 2.0;

            double openCut = 0.00013;
            double chamferSize = 0.001;
            const double minClear = 0.0015;
            const double openExtra = 0.003;

            object[] origBodies = (object[])swPart.GetBodies2((int)swBodyType_e.swSolidBody, false);
            if (origBodies == null || origBodies.Length == 0)
            {
                MessageBox.Show("No solid bodies found");
                return;
            }
            Body2 cavBody = (Body2)origBodies[0];

            double leftX, rightX, frontY, backY, dummy;
            cavBody.GetExtremePoint(-1, 0, 0, out leftX, out dummy, out dummy);
            cavBody.GetExtremePoint(1, 0, 0, out rightX, out dummy, out dummy);
            cavBody.GetExtremePoint(0, -1, 0, out dummy, out frontY, out dummy);
            cavBody.GetExtremePoint(0, 1, 0, out dummy, out backY, out dummy);

            double[] b = (double[])swPart.GetPartBox(true);
            double modMinX = b[0], modMinY = b[1], modMinZ = b[2];
            double modMaxX = b[3], modMaxY = b[4], modMaxZ = b[5];

            double minX = modMinX - wall, maxX = modMaxX + wall;
            double minY = modMinY - wall, maxY = modMaxY + wall;
            double minZ = modMinZ - wall, maxZ = modMaxZ + wall;

            switch (align)
            {
                case 1: minZ = modMinZ; break;
                case 2: maxZ = modMaxZ; break;
                case 3: minX = modMinX; break;
                case 4: maxX = modMaxX; break;
                case 5: minY = modMinY; break;
                case 6: maxY = modMaxY; break;
            }

            double sx = maxX - minX;
            double sy = maxY - minY;
            double sz = maxZ - minZ;
            double cx = (minX + maxX) / 2.0;
            double cy = (minY + maxY) / 2.0;
            double cz = (minZ + maxZ) / 2.0;

            // 1. Mold Box
            double[] boxData = new double[9];
            boxData[0] = cx; boxData[1] = cy; boxData[2] = minZ;
            boxData[3] = 0; boxData[4] = 0; boxData[5] = 1;
            boxData[6] = sx; boxData[7] = sy; boxData[8] = sz;
            Body2 boxBody = (Body2)swModeler.CreateBodyFromBox3(boxData);
            Feature boxFeat = (Feature)swPart.CreateFeatureFromBody3(boxBody, false, 0);
            boxFeat.Name = "Mold_Box";
            ColorFeature(boxFeat, 0.72, 0.72, 0.75, true);
            swModel.ForceRebuild3(true);
            UpdateProgress(15);

            // 2. Cavity
            object[] vBodies = (object[])swPart.GetBodies2((int)swBodyType_e.swSolidBody, false);
            swModel.ClearSelection2(true);
            swExt.SelectByID2("Mold_Box", "SOLIDBODY", 0, 0, 0, false, 1, null, 0);
            for (int i = 0; i < vBodies.Length; i++)
            {
                Body2 body = (Body2)vBodies[i];
                if (body.Name.IndexOf("Mold_Box", StringComparison.OrdinalIgnoreCase) < 0)
                    swExt.SelectByID2(body.Name, "SOLIDBODY", 0, 0, 0, true, 2, null, 0);
            }
            Feature cavFeat = (Feature)swFeatMgr.InsertCombineFeature((int)swBodyOperationType_e.SWBODYCUT, null, null);
            if (cavFeat != null) cavFeat.Name = "Cavity";
            swModel.ForceRebuild3(true);
            UpdateProgress(30);

            // 2.5 Thin open cut
            if (align >= 1 && align <= 6)
            {
                double[] cutData = new double[9];
                cutData[3] = 0; cutData[4] = 0; cutData[5] = 1;
                switch (align)
                {
                    case 1:
                        cutData[0] = cx; cutData[1] = cy; cutData[2] = minZ - openCut;
                        cutData[6] = sx + 0.02; cutData[7] = sy + 0.02; cutData[8] = openCut * 2;
                        break;
                    case 2:
                        cutData[0] = cx; cutData[1] = cy; cutData[2] = maxZ - openCut;
                        cutData[6] = sx + 0.02; cutData[7] = sy + 0.02; cutData[8] = openCut * 2;
                        break;
                    case 3:
                        cutData[0] = minX - openCut; cutData[1] = cy; cutData[2] = minZ;
                        cutData[6] = openCut * 2; cutData[7] = sy + 0.02; cutData[8] = sz + 0.02;
                        break;
                    case 4:
                        cutData[0] = maxX - openCut; cutData[1] = cy; cutData[2] = minZ;
                        cutData[6] = openCut * 2; cutData[7] = sy + 0.02; cutData[8] = sz + 0.02;
                        break;
                    case 5:
                        cutData[0] = cx; cutData[1] = minY - openCut; cutData[2] = minZ;
                        cutData[6] = sx + 0.02; cutData[7] = openCut * 2; cutData[8] = sz + 0.02;
                        break;
                    case 6:
                        cutData[0] = cx; cutData[1] = maxY - openCut; cutData[2] = minZ;
                        cutData[6] = sx + 0.02; cutData[7] = openCut * 2; cutData[8] = sz + 0.02;
                        break;
                }
                Body2 cutBody = (Body2)swModeler.CreateBodyFromBox3(cutData);
                if (cutBody != null)
                {
                    Feature cutFeat = (Feature)swPart.CreateFeatureFromBody3(cutBody, false, 0);
                    if (cutFeat != null)
                    {
                        cutFeat.Name = "OpenCut_Temp";
                        swModel.ForceRebuild3(true);

                        vBodies = (object[])swPart.GetBodies2((int)swBodyType_e.swSolidBody, false);
                        swModel.ClearSelection2(true);
                        string mainName = "";
                        for (int i = 0; i < vBodies.Length; i++)
                        {
                            Body2 body = (Body2)vBodies[i];
                            if (body.Name.IndexOf("OpenCut", StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                mainName = body.Name;
                                break;
                            }
                        }
                        if (mainName != "")
                        {
                            swExt.SelectByID2(mainName, "SOLIDBODY", 0, 0, 0, false, 1, null, 0);
                            swExt.SelectByID2("OpenCut_Temp", "SOLIDBODY", 0, 0, 0, true, 2, null, 0);
                            Feature openFeat = (Feature)swFeatMgr.InsertCombineFeature((int)swBodyOperationType_e.SWBODYCUT, null, null);
                            if (openFeat != null) openFeat.Name = "Open_0.05mm";
                        }
                    }
                }
                swModel.ForceRebuild3(true);
            }
            UpdateProgress(40);

            // ========== Pin positions ==========
            double maxRad = holeRadius;
            if (isScrewMode)
            {
                maxRad = Math.Max(maxRad, cbRadius);
                maxRad = Math.Max(maxRad, nutRadius);
            }
            double wallClear = maxRad + 0.0020;

            double desiredX1 = leftX - Math.Max(pinOff, minClear);
            double desiredX2 = rightX + Math.Max(pinOff, minClear);
            double desiredY1 = frontY - Math.Max(pinOff, minClear);
            double desiredY2 = backY + Math.Max(pinOff, minClear);

            double pX1 = Math.Max(minX + wallClear, desiredX1);
            double pX2 = Math.Min(maxX - wallClear, desiredX2);
            double pY1 = Math.Max(minY + wallClear, desiredY1);
            double pY2 = Math.Min(maxY - wallClear, desiredY2);

            if (align == 3) pX1 = Math.Max(pX1, minX + openExtra + maxRad);
            if (align == 4) pX2 = Math.Min(pX2, maxX - openExtra - maxRad);
            if (align == 5) pY1 = Math.Max(pY1, minY + openExtra + maxRad);
            if (align == 6) pY2 = Math.Min(pY2, maxY - openExtra - maxRad);

            pX1 = Math.Min(pX1, leftX - minClear);
            pX2 = Math.Max(pX2, rightX + minClear);
            pY1 = Math.Min(pY1, frontY - minClear);
            pY2 = Math.Max(pY2, backY + minClear);

            pX1 = Math.Max(minX + wallClear, pX1);
            pX2 = Math.Min(maxX - wallClear, pX2);
            pY1 = Math.Max(minY + wallClear, pY1);
            pY2 = Math.Min(maxY - wallClear, pY2);

            if (pX2 - pX1 < 0.018)
            {
                double mid = (pX1 + pX2) / 2.0;
                pX1 = Math.Max(minX + wallClear, mid - 0.012);
                pX2 = Math.Min(maxX - wallClear, mid + 0.012);
            }
            if (pY2 - pY1 < 0.018)
            {
                double mid = (pY1 + pY2) / 2.0;
                pY1 = Math.Max(minY + wallClear, mid - 0.012);
                pY2 = Math.Min(maxY - wallClear, mid + 0.012);
            }

            double[,] pinPos = new double[pinCount, 3];
            double axisX = 0, axisY = 0, axisZ = 1;
            double height = sz + 0.004;

            if (pinDir == 3) // Z direction (main case)
            {
                axisX = 0; axisY = 0; axisZ = 1;
                height = sz + 0.004;
                double startZ = minZ - 0.002;
                if (align == 1) startZ = minZ + openExtra;

                // Helper positions along edges
                double y33 = pY1 + (pY2 - pY1) * 0.25;
                double y50 = (pY1 + pY2) / 2.0;
                double y66 = pY1 + (pY2 - pY1) * 0.75;
                double x33 = pX1 + (pX2 - pX1) * 0.25;
                double x50 = (pX1 + pX2) / 2.0;
                double x66 = pX1 + (pX2 - pX1) * 0.75;

                if (pinCount == 4)
                {
                    pinPos[0, 0] = pX1; pinPos[0, 1] = pY1; pinPos[0, 2] = startZ;
                    pinPos[1, 0] = pX2; pinPos[1, 1] = pY1; pinPos[1, 2] = startZ;
                    pinPos[2, 0] = pX1; pinPos[2, 1] = pY2; pinPos[2, 2] = startZ;
                    pinPos[3, 0] = pX2; pinPos[3, 1] = pY2; pinPos[3, 2] = startZ;
                }
                else if (pinCount == 6)
                {
                    // 4 corners + 2 on the opposite side of the cut
                    pinPos[0, 0] = pX1; pinPos[0, 1] = pY1; pinPos[0, 2] = startZ;
                    pinPos[1, 0] = pX2; pinPos[1, 1] = pY1; pinPos[1, 2] = startZ;
                    pinPos[2, 0] = pX1; pinPos[2, 1] = pY2; pinPos[2, 2] = startZ;
                    pinPos[3, 0] = pX2; pinPos[3, 1] = pY2; pinPos[3, 2] = startZ;

                    if (align == 3) // Left open → extras on RIGHT
                    {
                        pinPos[4, 0] = pX2; pinPos[4, 1] = y33; pinPos[4, 2] = startZ;
                        pinPos[5, 0] = pX2; pinPos[5, 1] = y66; pinPos[5, 2] = startZ;
                    }
                    else if (align == 4) // Right open → extras on LEFT
                    {
                        pinPos[4, 0] = pX1; pinPos[4, 1] = y33; pinPos[4, 2] = startZ;
                        pinPos[5, 0] = pX1; pinPos[5, 1] = y66; pinPos[5, 2] = startZ;
                    }
                    else if (align == 5) // Front open → extras on BACK
                    {
                        pinPos[4, 0] = x33; pinPos[4, 1] = pY2; pinPos[4, 2] = startZ;
                        pinPos[5, 0] = x66; pinPos[5, 1] = pY2; pinPos[5, 2] = startZ;
                    }
                    else if (align == 6) // Back open → extras on FRONT
                    {
                        pinPos[4, 0] = x33; pinPos[4, 1] = pY1; pinPos[4, 2] = startZ;
                        pinPos[5, 0] = x66; pinPos[5, 1] = pY1; pinPos[5, 2] = startZ;
                    }
                    else // Center - extras on left and right
                    {
                        pinPos[4, 0] = pX1; pinPos[4, 1] = y50; pinPos[4, 2] = startZ;
                        pinPos[5, 0] = pX2; pinPos[5, 1] = y50; pinPos[5, 2] = startZ;
                    }
                }
                else // 9 pins
                {
                    // 3 + 3 + 3 on three sides, NEVER on the open side
                    // If no open side (Center) → distribute on all 4 sides

                    if (align == 3) // Left open → 3 on Right, 3 on Front, 3 on Back
                    {
                        // Right side (3)
                        pinPos[0, 0] = pX2; pinPos[0, 1] = y33; pinPos[0, 2] = startZ;
                        pinPos[1, 0] = pX2; pinPos[1, 1] = y50; pinPos[1, 2] = startZ;
                        pinPos[2, 0] = pX2; pinPos[2, 1] = y66; pinPos[2, 2] = startZ;
                        // Front side (3)
                        pinPos[3, 0] = x33; pinPos[3, 1] = pY1; pinPos[3, 2] = startZ;
                        pinPos[4, 0] = x50; pinPos[4, 1] = pY1; pinPos[4, 2] = startZ;
                        pinPos[5, 0] = x66; pinPos[5, 1] = pY1; pinPos[5, 2] = startZ;
                        // Back side (3)
                        pinPos[6, 0] = x33; pinPos[6, 1] = pY2; pinPos[6, 2] = startZ;
                        pinPos[7, 0] = x50; pinPos[7, 1] = pY2; pinPos[7, 2] = startZ;
                        pinPos[8, 0] = x66; pinPos[8, 1] = pY2; pinPos[8, 2] = startZ;
                    }
                    else if (align == 4) // Right open → 3 on Left, 3 on Front, 3 on Back
                    {
                        pinPos[0, 0] = pX1; pinPos[0, 1] = y33; pinPos[0, 2] = startZ;
                        pinPos[1, 0] = pX1; pinPos[1, 1] = y50; pinPos[1, 2] = startZ;
                        pinPos[2, 0] = pX1; pinPos[2, 1] = y66; pinPos[2, 2] = startZ;
                        pinPos[3, 0] = x33; pinPos[3, 1] = pY1; pinPos[3, 2] = startZ;
                        pinPos[4, 0] = x50; pinPos[4, 1] = pY1; pinPos[4, 2] = startZ;
                        pinPos[5, 0] = x66; pinPos[5, 1] = pY1; pinPos[5, 2] = startZ;
                        pinPos[6, 0] = x33; pinPos[6, 1] = pY2; pinPos[6, 2] = startZ;
                        pinPos[7, 0] = x50; pinPos[7, 1] = pY2; pinPos[7, 2] = startZ;
                        pinPos[8, 0] = x66; pinPos[8, 1] = pY2; pinPos[8, 2] = startZ;
                    }
                    else if (align == 5) // Front open → 3 on Back, 3 on Left, 3 on Right
                    {
                        pinPos[0, 0] = x33; pinPos[0, 1] = pY2; pinPos[0, 2] = startZ;
                        pinPos[1, 0] = x50; pinPos[1, 1] = pY2; pinPos[1, 2] = startZ;
                        pinPos[2, 0] = x66; pinPos[2, 1] = pY2; pinPos[2, 2] = startZ;
                        pinPos[3, 0] = pX1; pinPos[3, 1] = y33; pinPos[3, 2] = startZ;
                        pinPos[4, 0] = pX1; pinPos[4, 1] = y50; pinPos[4, 2] = startZ;
                        pinPos[5, 0] = pX1; pinPos[5, 1] = y66; pinPos[5, 2] = startZ;
                        pinPos[6, 0] = pX2; pinPos[6, 1] = y33; pinPos[6, 2] = startZ;
                        pinPos[7, 0] = pX2; pinPos[7, 1] = y50; pinPos[7, 2] = startZ;
                        pinPos[8, 0] = pX2; pinPos[8, 1] = y66; pinPos[8, 2] = startZ;
                    }
                    else if (align == 6) // Back open → 3 on Front, 3 on Left, 3 on Right
                    {
                        pinPos[0, 0] = x33; pinPos[0, 1] = pY1; pinPos[0, 2] = startZ;
                        pinPos[1, 0] = x50; pinPos[1, 1] = pY1; pinPos[1, 2] = startZ;
                        pinPos[2, 0] = x66; pinPos[2, 1] = pY1; pinPos[2, 2] = startZ;
                        pinPos[3, 0] = pX1; pinPos[3, 1] = y33; pinPos[3, 2] = startZ;
                        pinPos[4, 0] = pX1; pinPos[4, 1] = y50; pinPos[4, 2] = startZ;
                        pinPos[5, 0] = pX1; pinPos[5, 1] = y66; pinPos[5, 2] = startZ;
                        pinPos[6, 0] = pX2; pinPos[6, 1] = y33; pinPos[6, 2] = startZ;
                        pinPos[7, 0] = pX2; pinPos[7, 1] = y50; pinPos[7, 2] = startZ;
                        pinPos[8, 0] = pX2; pinPos[8, 1] = y66; pinPos[8, 2] = startZ;
                    }
                    else // Center (no open) → pins on all 4 sides
                    {
                        // Left 3
                        pinPos[0, 0] = pX1; pinPos[0, 1] = y33; pinPos[0, 2] = startZ;
                        pinPos[1, 0] = pX1; pinPos[1, 1] = y50; pinPos[1, 2] = startZ;
                        pinPos[2, 0] = pX1; pinPos[2, 1] = y66; pinPos[2, 2] = startZ;
                        // Right 3
                        pinPos[3, 0] = pX2; pinPos[3, 1] = y33; pinPos[3, 2] = startZ;
                        pinPos[4, 0] = pX2; pinPos[4, 1] = y50; pinPos[4, 2] = startZ;
                        pinPos[5, 0] = pX2; pinPos[5, 1] = y66; pinPos[5, 2] = startZ;
                        // Front 2 + Back 1 (or distribute)
                        pinPos[6, 0] = x33; pinPos[6, 1] = pY1; pinPos[6, 2] = startZ;
                        pinPos[7, 0] = x66; pinPos[7, 1] = pY1; pinPos[7, 2] = startZ;
                        pinPos[8, 0] = x50; pinPos[8, 1] = pY2; pinPos[8, 2] = startZ;
                    }
                }
            }
            else
            {
                // For X and Y directions keep simple 4/6 logic (less used)
                // ... (same as previous for brevity, can be expanded later)
                // For now fall back to 4 corners style
                axisX = (pinDir == 1) ? 1 : 0;
                axisY = (pinDir == 2) ? 1 : 0;
                axisZ = 0;
                height = (pinDir == 1) ? sx + 0.004 : sy + 0.004;

                for (int i = 0; i < pinCount && i < 4; i++)
                {
                    pinPos[i, 0] = (i % 2 == 0) ? pX1 : pX2;
                    pinPos[i, 1] = (i < 2) ? pY1 : pY2;
                    pinPos[i, 2] = (minZ + maxZ) / 2;
                }
            }

            // Create hole bodies
            for (int i = 0; i < pinCount; i++)
            {
                double[] cylData = new double[8];
                cylData[0] = pinPos[i, 0];
                cylData[1] = pinPos[i, 1];
                cylData[2] = pinPos[i, 2];
                cylData[3] = axisX; cylData[4] = axisY; cylData[5] = axisZ;
                cylData[6] = holeRadius;
                cylData[7] = height;
                Body2 cylBody = (Body2)swModeler.CreateBodyFromCyl(cylData);
                Feature cylFeat = (Feature)swPart.CreateFeatureFromBody3(cylBody, false, 0);
                cylFeat.Name = "PinBody_" + (i + 1);
                ColorFeature(cylFeat, 0.95, 0.12, 0.1, false);

                if (isScrewMode)
                {
                    double[] cbData = new double[8];
                    cbData[0] = pinPos[i, 0];
                    cbData[1] = pinPos[i, 1];
                    cbData[2] = pinPos[i, 2];
                    cbData[3] = axisX; cbData[4] = axisY; cbData[5] = axisZ;
                    cbData[6] = cbRadius;
                    cbData[7] = cbDepth;
                    Body2 cbBody = (Body2)swModeler.CreateBodyFromCyl(cbData);
                    Feature cbFeat = (Feature)swPart.CreateFeatureFromBody3(cbBody, false, 0);
                    cbFeat.Name = "CboreBody_" + (i + 1);
                    ColorFeature(cbFeat, 0.85, 0.25, 0.15, false);

                    double[] underData = new double[8];
                    underData[0] = pinPos[i, 0] + axisX * cbDepth;
                    underData[1] = pinPos[i, 1] + axisY * cbDepth;
                    underData[2] = pinPos[i, 2] + axisZ * cbDepth;
                    underData[3] = axisX; underData[4] = axisY; underData[5] = axisZ;
                    underData[6] = underRadius;
                    underData[7] = underDepth;
                    Body2 underBody = (Body2)swModeler.CreateBodyFromCyl(underData);
                    Feature underFeat = (Feature)swPart.CreateFeatureFromBody3(underBody, false, 0);
                    underFeat.Name = "UnderBody_" + (i + 1);
                    ColorFeature(underFeat, 0.75, 0.35, 0.20, false);

                    double[] nutData = new double[8];
                    nutData[0] = pinPos[i, 0] + axisX * (height - nutDepth);
                    nutData[1] = pinPos[i, 1] + axisY * (height - nutDepth);
                    nutData[2] = pinPos[i, 2] + axisZ * (height - nutDepth);
                    nutData[3] = axisX; nutData[4] = axisY; nutData[5] = axisZ;
                    nutData[6] = nutRadius;
                    nutData[7] = nutDepth + 0.001;
                    Body2 nutBody = (Body2)swModeler.CreateBodyFromCyl(nutData);
                    Feature nutFeat = (Feature)swPart.CreateFeatureFromBody3(nutBody, false, 0);
                    nutFeat.Name = "NutBody_" + (i + 1);
                    ColorFeature(nutFeat, 0.2, 0.6, 0.9, false);
                }
            }
            swModel.ForceRebuild3(true);
            UpdateProgress(55);

            // Combine
            vBodies = (object[])swPart.GetBodies2((int)swBodyType_e.swSolidBody, false);
            swModel.ClearSelection2(true);
            string mainBodyName = "";
            for (int i = 0; i < vBodies.Length; i++)
            {
                Body2 body = (Body2)vBodies[i];
                string n = body.Name;
                if (n.IndexOf("PinBody_", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("CboreBody_", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("UnderBody_", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("NutBody_", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    mainBodyName = n;
                    break;
                }
            }
            if (mainBodyName == "")
            {
                MessageBox.Show("Main body not found");
                return;
            }

            swExt.SelectByID2(mainBodyName, "SOLIDBODY", 0, 0, 0, false, 1, null, 0);
            for (int i = 1; i <= pinCount; i++)
            {
                swExt.SelectByID2("PinBody_" + i, "SOLIDBODY", 0, 0, 0, true, 2, null, 0);
                if (isScrewMode)
                {
                    swExt.SelectByID2("CboreBody_" + i, "SOLIDBODY", 0, 0, 0, true, 2, null, 0);
                    swExt.SelectByID2("UnderBody_" + i, "SOLIDBODY", 0, 0, 0, true, 2, null, 0);
                    swExt.SelectByID2("NutBody_" + i, "SOLIDBODY", 0, 0, 0, true, 2, null, 0);
                }
            }

            Feature pinFeat = (Feature)swFeatMgr.InsertCombineFeature((int)swBodyOperationType_e.SWBODYCUT, null, null);
            if (pinFeat != null)
                pinFeat.Name = isScrewMode ? "Screw_Holes_Full" : "Pin_Holes";
            swModel.ForceRebuild3(true);
            UpdateProgress(70);

            // Chamfer
            if (!isScrewMode)
            {
                swModel.ClearSelection2(true);
                int edgeCount = 0;
                if (swExt.SelectByID2("Pin_Holes", "BODYFEATURE", 0, 0, 0, false, 0, null, 0))
                {
                    Feature swFeat = (Feature)swSelMgr.GetSelectedObject6(1, -1);
                    if (swFeat != null)
                    {
                        object[] swFaces = (object[])swFeat.GetFaces();
                        if (swFaces != null)
                        {
                            for (int j = 0; j < swFaces.Length; j++)
                            {
                                Face2 swFace = (Face2)swFaces[j];
                                object[] swEdges = (object[])swFace.GetEdges();
                                if (swEdges != null)
                                {
                                    for (int k = 0; k < swEdges.Length; k++)
                                    {
                                        Edge swEdge = (Edge)swEdges[k];
                                        Entity swEnt = (Entity)swEdge;
                                        if (swEnt.Select4(true, null)) edgeCount++;
                                    }
                                }
                            }
                        }
                    }
                }
                if (edgeCount > 0)
                {
                    double angleRad = 45.0 * Math.PI / 180.0;
                    Feature chamferFeat = (Feature)swFeatMgr.InsertFeatureChamfer(1, 1, chamferSize, angleRad, 0, 0, 0, 0);
                    if (chamferFeat != null) chamferFeat.Name = "Pin_Chamfers";
                }
                swModel.ForceRebuild3(true);
            }
            UpdateProgress(80);

            // Split
            swModel.ClearSelection2(true);
            double faceX2 = cx, faceY2 = cy, faceZ2 = maxZ;
            double offsetDist = -sz / 2.0;
            if (splitDir == 1)
            {
                faceX2 = maxX; faceY2 = cy; faceZ2 = cz;
                offsetDist = -sx / 2.0;
            }
            else if (splitDir == 2)
            {
                faceX2 = cx; faceY2 = maxY; faceZ2 = cz;
                offsetDist = -sy / 2.0;
            }

            boolstatus = swExt.SelectByID2("", "FACE", faceX2, faceY2, faceZ2, false, 0, null, 0);
            if (boolstatus)
            {
                RefPlane midPlane = (RefPlane)swFeatMgr.InsertRefPlane(8, offsetDist, 0, 0, 0, 0);
                if (midPlane != null)
                {
                    Feature midPlaneFeat = (Feature)midPlane;
                    midPlaneFeat.Name = "Split_Plane";
                }
            }
            swModel.ForceRebuild3(true);

            swModel.ClearSelection2(true);
            boolstatus = swExt.SelectByID2("Split_Plane", "PLANE", 0, 0, 0, true, 0, null, 0);
            if (boolstatus)
            {
                object[] vResultingBodies = (object[])swFeatMgr.PreSplitBody2();
                swModel.ClearSelection2(true);
                if (vResultingBodies != null && vResultingBodies.Length > 0)
                {
                    int bodyCount = vResultingBodies.Length;
                    object[] bodiesToMark = new object[bodyCount];
                    string[] bodyNames = new string[bodyCount];
                    object[] bodyOrigins = new object[bodyCount];
                    for (int ii = 0; ii < bodyCount; ii++)
                    {
                        bodiesToMark[ii] = vResultingBodies[ii];
                        bodyNames[ii] = "";
                        bodyOrigins[ii] = null;
                    }
                    DispatchWrapper[] preSplitBodies = ObjectArrayToDispatchWrapperArray(bodiesToMark);
                    DispatchWrapper[] originsToUse = ObjectArrayToDispatchWrapperArray(bodyOrigins);
                    Feature splitFeat = (Feature)swFeatMgr.PostSplitBody2(preSplitBodies, true, originsToUse, bodyNames, "");
                    if (splitFeat != null)
                    {
                        splitFeat.Name = "Split_Halves_SUPPRESSED";
                        splitFeat.SetSuppression2(0, 1, null);
                    }
                }
            }
            swModel.ForceRebuild3(true);
            UpdateProgress(95);

            object[] finalBodies = (object[])swPart.GetBodies2((int)swBodyType_e.swSolidBody, false);
            if (finalBodies != null && finalBodies.Length > 0)
            {
                Body2 finalBody = (Body2)finalBodies[0];
                double[] matFinal = new double[9] { 0.72, 0.72, 0.75, 0.4, 0.6, 0.9, 0.75, 0, 0 };
                finalBody.MaterialPropertyValues2 = matFinal;
            }

            swModel.ForceRebuild3(true);
            swModel.ViewZoomtofit2();
            UpdateProgress(100);

            string modeMsg = isScrewMode ? " (Head + Fillet + Nut)" : " (Custom)";
            MessageBox.Show("Mold created!\nPins: " + pinCount + modeMsg + "\nMin distance to cavity = 1.5 mm");
        }

        private void ColorFeature(Feature feat, double r, double g, double b, bool metallic)
        {
            if (feat == null) return;
            double[] mat = new double[9];
            mat[0] = r; mat[1] = g; mat[2] = b;
            if (metallic)
            {
                mat[3] = 0.4; mat[4] = 0.6; mat[5] = 0.9; mat[6] = 0.75;
            }
            else
            {
                mat[3] = 0.5; mat[4] = 0.7; mat[5] = 0.3; mat[6] = 0.4;
            }
            mat[7] = 0; mat[8] = 0;
            feat.SetMaterialPropertyValues2(mat, 1, null);
        }

        private void txtPinDia_TextChanged(object sender, EventArgs e) { }
        private void txtPinOff_TextChanged(object sender, EventArgs e) { }
        private void label5_Click(object sender, EventArgs e) { }
        private void Form1_Load(object sender, EventArgs e) { }
    }
}
