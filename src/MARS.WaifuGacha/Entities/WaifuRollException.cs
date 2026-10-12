using System;

namespace MARS.WaifuGacha.Entities;

public class WaifuRollException(string message = "") : Exception;

public class WaifuMergeException(string message = "") : Exception;
