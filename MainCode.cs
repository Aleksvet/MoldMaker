using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace MoldMaker_by_LEX
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
            InitForm();
        }

        private void InitForm()
        {
            this.Text = "🧱 Mold Maker v0.9";
            btnCreate.Text = "✅ Create";
            btnCancel.Text = "❌ Cancel";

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
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.Close();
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

            if (pinDia <= 0) pinDia = 3;
            if (pinOff <= 0) pinOff = 3;

            int pinDir = cmbPinDir.SelectedIndex + 1;
            int align = cmbAlign.SelectedIndex;
            int splitDir = cmbSplitDir.SelectedIndex + 1;

            try
            {
                CreateMold(wall / 1000.0, pinDia / 1000.0, pinOff / 1000.0, pinDir, align, splitDir);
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

        private void CreateMold(double wall, double pinDia, double pinOff, int pinDir, int align, int splitDir)
        {
            SldWorks swApp = null;
            try
            {
                swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
            }
            catch
            {
                MessageBox.Show("SolidWorks is not running");
                return;
            }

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

            double pinRadius = pinDia / 2.0;
            double openCut = 0.00005;
            double chamferSize = 0.001;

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
            UpdateProgress(20);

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
            UpdateProgress(40);

            // 2.5 Open 0.05 mm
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
                        ColorFeature(cutFeat, 1.0, 0.92, 0.1, false);
                        swModel.ForceRebuild3(true);

                        vBodies = (object[])swPart.GetBodies2((int)swBodyType_e.swSolidBody, false);
                        swModel.ClearSelection2(true);

                        string mainName = "";
                        for (int i = 0; i < vBodies.Length; i++)
                        {
                            Body2 body = (Body2)vBodies[i];
                            if (body.Name.IndexOf("OpenCut", StringComparison.OrdinalIgnoreCase) < 0 &&
                                body.Name.IndexOf("PinBody", StringComparison.OrdinalIgnoreCase) < 0)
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
            UpdateProgress(50);

            // 3. Pins
            double[,] pinPos = new double[4, 3];
            double axisX = 0, axisY = 0, axisZ = 1;
            double height = sz + 0.004;

            double pX1 = Math.Max(modMinX - pinOff, minX + pinOff);
            double pX2 = Math.Min(modMaxX + pinOff, maxX - pinOff);
            double pY1 = Math.Max(modMinY - pinOff, minY + pinOff);
            double pY2 = Math.Min(modMaxY + pinOff, maxY - pinOff);
            double pZ1 = Math.Max(modMinZ - pinOff, minZ + pinOff);
            double pZ2 = Math.Min(modMaxZ + pinOff, maxZ - pinOff);

            if (pinDir == 1)
            {
                axisX = 1; axisY = 0; axisZ = 0; height = sx + 0.004;
                pinPos[0, 0] = minX - 0.002; pinPos[0, 1] = pY1; pinPos[0, 2] = pZ1;
                pinPos[1, 0] = minX - 0.002; pinPos[1, 1] = pY2; pinPos[1, 2] = pZ1;
                pinPos[2, 0] = minX - 0.002; pinPos[2, 1] = pY1; pinPos[2, 2] = pZ2;
                pinPos[3, 0] = minX - 0.002; pinPos[3, 1] = pY2; pinPos[3, 2] = pZ2;
            }
            else if (pinDir == 2)
            {
                axisX = 0; axisY = 1; axisZ = 0; height = sy + 0.004;
                pinPos[0, 0] = pX1; pinPos[0, 1] = minY - 0.002; pinPos[0, 2] = pZ1;
                pinPos[1, 0] = pX2; pinPos[1, 1] = minY - 0.002; pinPos[1, 2] = pZ1;
                pinPos[2, 0] = pX1; pinPos[2, 1] = minY - 0.002; pinPos[2, 2] = pZ2;
                pinPos[3, 0] = pX2; pinPos[3, 1] = minY - 0.002; pinPos[3, 2] = pZ2;
            }
            else
            {
                axisX = 0; axisY = 0; axisZ = 1; height = sz + 0.004;
                pinPos[0, 0] = pX1; pinPos[0, 1] = pY1; pinPos[0, 2] = minZ - 0.002;
                pinPos[1, 0] = pX2; pinPos[1, 1] = pY1; pinPos[1, 2] = minZ - 0.002;
                pinPos[2, 0] = pX1; pinPos[2, 1] = pY2; pinPos[2, 2] = minZ - 0.002;
                pinPos[3, 0] = pX2; pinPos[3, 1] = pY2; pinPos[3, 2] = minZ - 0.002;
            }

            for (int i = 0; i < 4; i++)
            {
                double[] cylData = new double[8];
                cylData[0] = pinPos[i, 0];
                cylData[1] = pinPos[i, 1];
                cylData[2] = pinPos[i, 2];
                cylData[3] = axisX; cylData[4] = axisY; cylData[5] = axisZ;
                cylData[6] = pinRadius;
                cylData[7] = height;

                Body2 cylBody = (Body2)swModeler.CreateBodyFromCyl(cylData);
                Feature cylFeat = (Feature)swPart.CreateFeatureFromBody3(cylBody, false, 0);
                cylFeat.Name = "PinBody_" + (i + 1).ToString();
                ColorFeature(cylFeat, 0.95, 0.12, 0.1, false);
            }
            swModel.ForceRebuild3(true);
            UpdateProgress(60);

            // 4. Subtract pins
            vBodies = (object[])swPart.GetBodies2((int)swBodyType_e.swSolidBody, false);
            swModel.ClearSelection2(true);

            string mainBodyName = "";
            for (int i = 0; i < vBodies.Length; i++)
            {
                Body2 body = (Body2)vBodies[i];
                if (body.Name.IndexOf("PinBody_", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    mainBodyName = body.Name;
                    break;
                }
            }

            if (mainBodyName == "")
            {
                MessageBox.Show("Main body not found");
                return;
            }

            swExt.SelectByID2(mainBodyName, "SOLIDBODY", 0, 0, 0, false, 1, null, 0);
            for (int i = 1; i <= 4; i++)
                swExt.SelectByID2("PinBody_" + i.ToString(), "SOLIDBODY", 0, 0, 0, true, 2, null, 0);

            Feature pinFeat = (Feature)swFeatMgr.InsertCombineFeature((int)swBodyOperationType_e.SWBODYCUT, null, null);
            if (pinFeat != null) pinFeat.Name = "Pin_Holes";
            swModel.ForceRebuild3(true);
            UpdateProgress(75);

            // 5. Chamfer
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
                                    if (swEnt.Select4(true, null))
                                        edgeCount++;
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
            UpdateProgress(85);

            // 6. Split (official C# pattern)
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

                    Feature splitFeat = (Feature)swFeatMgr.PostSplitBody2(
                        preSplitBodies, true, originsToUse, bodyNames, "");

                    if (splitFeat != null)
                    {
                        splitFeat.Name = "Split_Halves_SUPPRESSED";
                        splitFeat.SetSuppression2(0, 1, null);
                    }
                }
            }

            swModel.ForceRebuild3(true);
            UpdateProgress(95);

            // Final color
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

            MessageBox.Show("Mold created successfully!\nSplit is SUPPRESSED");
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

        private void Form1_Load(object sender, EventArgs e)
        {

        }
    }
}
